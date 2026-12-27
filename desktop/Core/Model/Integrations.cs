using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// What a device maker's format needs a project to keep (docs/schema-4.ru.md): "integrations": { "<name>": { … } } of the
// project, of a page or of a layer. The editor does not read it and hands it on as it is, also when it does not know the
// name. One rule is common: "ids" holds numbers the maker tells elements apart by. Each is the only one of its kind in the
// project, so a copy gets the next free one. A new element gets one where the project itself says so in "numbers"
// (NumberRule), and has none otherwise.
internal static class Integrations
{
    public const string Field = "integrations";
    private const string Ids = "ids", Rules = "numbers";
    private const int Largest = 65535;

    // The numbers stood on the elements themselves in versions 1 to 3, for one maker alone
    public const string Earlier = "extron";
    private static readonly string[] EarlierIds = ["objectId", "controlId"];

    public static void Check(JsonObject element)
    {
        if (element.TryGetPropertyValue(Field, out var all) && !(all is JsonObject named && named.All(one => DocumentRules.IsKey(one.Key) && one.Value is JsonObject)))
            throw new InvalidDataException($"'{Field}' holds an object for each integration.");
    }

    // The project's own part, besides
    public static void CheckRules(JsonObject project)
    {
        foreach (var (name, one) in project[Field] as JsonObject ?? [])
            if (one!.AsObject().TryGetPropertyValue(Rules, out var rules) && !(rules is JsonObject named && named.All(rule => DocumentRules.IsName(rule.Key) &&
                rule.Value is JsonArray kinds && kinds.All(kind => kind is JsonValue value && value.TryGetValue(out string? text) && DocumentRules.IsKey(text)))))
                throw new InvalidDataException($"'{Rules}' of '{name}' lists for each number the kinds of elements that have it.");
    }

    public static List<NumberRule> RulesOf(JsonObject project) =>
        [.. from one in project[Field] as JsonObject ?? []
            from rule in one.Value![Rules] as JsonObject ?? []
            select new NumberRule(one.Key, rule.Key, [.. rule.Value!.AsArray().Select(kind => kind!.GetValue<string>())])];

    // The rules of an integration the project does not have yet
    public static bool AddRules(JsonObject project, IEnumerable<NumberRule> rules)
    {
        bool added = false;
        foreach (var those in rules.GroupBy(rule => rule.Integration))
        {
            var all = project[Field] as JsonObject;
            if (all is null) project[Field] = all = [];
            var one = all[those.Key] as JsonObject;
            if (one is null) all[those.Key] = one = [];
            if (one.ContainsKey(Rules)) continue;
            one[Rules] = new JsonObject(those.Select(rule => KeyValuePair.Create(rule.Name, (JsonNode?)new JsonArray([.. rule.Kinds.Select(kind => (JsonNode?)kind)]))));
            added = true;
        }
        return added;
    }

    // integrations.<name>.ids.<number>: the path a person's own number is set by
    public static bool IsNumber(string[] path) => path is [Field, _, Ids, _];

    public static int Parse(string text) => int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id) && id is >= 1 and <= Largest
        ? id : throw new InvalidOperationException($"Enter an unused number from 1 to {Largest}.");

    // A page or a layer of an earlier version
    public static void Adopt(JsonObject element)
    {
        var ids = new JsonObject();
        foreach (string field in EarlierIds)
        {
            var id = element[field];
            element.Remove(field);
            if (id is not null) ids[field] = id;
        }
        if (ids.Count > 0) element[Field] = new JsonObject { [Earlier] = new JsonObject { [Ids] = ids } };
    }

    private static IEnumerable<(string Name, JsonObject Ids)> Of(JsonObject element)
    {
        foreach (var (name, one) in element[Field] as JsonObject ?? [])
            if (one?[Ids] is JsonObject ids) yield return (name, ids);
    }

    private static int? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue(out int id) && id is >= 1 and <= Largest ? id : null;

    // The numbers a project has given
    public sealed class Numbers
    {
        private readonly Dictionary<(string, string), HashSet<int>> taken = [];

        public Numbers(IEnumerable<JsonObject> elements)
        {
            foreach (var element in elements)
                foreach (var (name, ids) in Of(element))
                    foreach (var (kind, node) in ids)
                        if (Number(node) is { } id) Taken(name, kind).Add(id);
        }

        private HashSet<int> Taken(string name, string kind) => taken.TryGetValue((name, kind), out var those) ? those : taken[(name, kind)] = [];

        // copy: a record of the caller's own. keep: its numbers stay while they are free, as of a layer cut and pasted
        public void Give(JsonObject copy, bool keep = false)
        {
            foreach (var (name, ids) in Of(copy))
                foreach (string kind in ids.Select(one => one.Key).ToList())
                {
                    if (Number(ids[kind]) is not { } id) continue;
                    var those = Taken(name, kind);
                    if (keep && those.Add(id)) continue;
                    ids[kind] = id = Free(those, id, kind);
                    those.Add(id);
                }
        }

        // The numbers a new element is to have and has not: the lowest free ones
        public void Make(JsonObject element, IEnumerable<NumberRule> rules)
        {
            string kind = element["kind"]?.GetValue<string>() ?? "page";
            foreach (var rule in rules)
            {
                if (!rule.Kinds.Contains(kind) && !(kind != "page" && rule.Kinds.Contains("layer"))) continue;
                if (Number(element[Field]?[rule.Integration]?[Ids]?[rule.Name]) is not null) continue;
                var those = Taken(rule.Integration, rule.Name);
                int id = Free(those, Largest, rule.Name);
                those.Add(id);
                var all = element[Field] as JsonObject;
                if (all is null) element[Field] = all = [];
                var one = all[rule.Integration] as JsonObject;
                if (one is null) all[rule.Integration] = one = [];
                var ids = one[Ids] as JsonObject;
                if (ids is null) one[Ids] = ids = [];
                ids[rule.Name] = id;
            }
        }

        // Upward from the original, then from the start, so copies stay near it
        private static int Free(HashSet<int> those, int from, string kind)
        {
            for (int step = 1; step <= Largest; step++)
                if ((from - 1 + step) % Largest + 1 is var id && !those.Contains(id)) return id;
            throw new InvalidOperationException($"No free {kind} in 1–{Largest}.");
        }
    }
}

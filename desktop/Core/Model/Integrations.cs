using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// A number an element must not have (Integrations.Wrong): another one of the project has it too, or it is none the
// format takes. Layer is null for a screen's own. Value is as the file has it.
public sealed record WrongNumber(string Screen, string? Layer, string Path, string Label, string Value, bool Taken);

// What a device maker's format needs a project to keep (docs/schema-4.ru.md): "integrations": { "<name>": { … } } of the
// project, of a page or of a layer. The editor does not read it and hands it on as it is, also when it does not know the
// name. One rule is common: "ids" holds numbers the maker tells elements apart by. Each is the only one of its kind in the
// project, so a copy gets the next free one. Which elements must have one says the program (NumberRule), not the project:
// one that lacks it gets it as the project opens.
internal static class Integrations
{
    public const string Field = "integrations";
    public const string Ids = "ids";
    private const int Largest = 65535;

    public static void Check(JsonObject element)
    {
        if (element.TryGetPropertyValue(Field, out var all) && !(all is JsonObject named && named.All(one => DocumentRules.IsKey(one.Key) && one.Value is JsonObject)))
            throw new InvalidDataException($"'{Field}' holds an object for each integration.");
    }

    // Whether a field is a maker's data, and who may set it: a person the numbers whose rule says so, an agent none
    // (docs/research/agents, decision 7). The window, the agent and the document ask here alone.
    public static bool IsOwn(string field) => field == Field || field.StartsWith(Field + ".", StringComparison.Ordinal);

    public static bool MaySet(string field, bool agent = false) => !agent && ProjectSetup.Current.Numbers.Any(rule => rule.Editable && rule.Path == field);

    public static int Parse(string text, string field, JsonObject element)
    {
        if (!MaySet(field)) throw new InvalidOperationException(GivenByProgram);
        int last = Limit(ProjectSetup.Current.Numbers.First(rule => rule.Path == field), KindOf(element));
        return int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int id) && id >= 1 && id <= last
            ? id : throw new InvalidOperationException($"Enter an unused number from 1 to {last}.");
    }

    public const string GivenByProgram = "This number is given by the program.";

    private static IEnumerable<(string Name, JsonObject Ids)> Of(JsonObject element)
    {
        foreach (var (name, one) in element[Field] as JsonObject ?? [])
            if (one?[Ids] is JsonObject ids) yield return (name, ids);
    }

    // One larger than those given here is a number all the same: a maker's format may take it
    private static int? Number(JsonNode? node) => node is JsonValue value && value.TryGetValue(out int id) && id >= 1 ? id : null;

    // The numbers of a project that are used twice or that the format does not take, in the order of the elements. The
    // project opens with them and nothing changes them by itself: a program outside may count on each. Kind is null for
    // the special screen, whose number is the maker's own. How large a number may be says the program (ProjectSetup).
    public static IReadOnlyList<WrongNumber> Wrong(IEnumerable<(string Screen, string? Layer, string? Kind, JsonObject Element)> elements)
    {
        var all = elements.Select(one => (one.Screen, one.Layer, one.Kind, Given: ReadGiven(one.Element))).Where(one => one.Given.Length > 0).ToList();
        var kinds = new Dictionary<(string, string), (HashSet<int> Seen, HashSet<int> Twice, NumberRule? Rule)>();
        foreach (var (_, _, _, given) in all)
            foreach (var one in given)
            {
                if (!kinds.TryGetValue((one.Integration, one.Name), out var those))
                    kinds[(one.Integration, one.Name)] = those = ([], [], ProjectSetup.Current.Numbers.FirstOrDefault(rule => rule.Integration == one.Integration && rule.Name == one.Name));
                if (one.Number is { } id && !those.Seen.Add(id)) those.Twice.Add(id);
            }
        var wrong = new List<WrongNumber>();
        foreach (var (screen, layer, kind, given) in all)
            foreach (var one in given)
            {
                var (_, twice, rule) = kinds[(one.Integration, one.Name)];
                bool taken = one.Number is { } id && twice.Contains(id);
                if (taken || one.Number is not { } number || number > Last(rule, kind))
                    wrong.Add(new(screen, layer, $"{Field}.{one.Integration}.{Ids}.{one.Name}", rule is { Label.Length: > 0 } ? rule.Label : one.Name, one.Value.ToJsonString(), taken));
            }
        return wrong;
    }

    private static (string Integration, string Name, int? Number, JsonValue Value)[] ReadGiven(JsonObject element)
    {
        if (element[Field] is not JsonObject) return [];
        var given = new List<(string, string, int?, JsonValue)>();
        foreach (var (name, ids) in Of(element))
            foreach (var (kind, node) in ids)
                if (node is JsonValue value && value.GetValueKind() == JsonValueKind.Number) given.Add((name, kind, Number(value), value));
        return [.. given];
    }

    private static int Last(NumberRule? rule, string? kind) => kind is null || rule?.Largest is not { } largest ? int.MaxValue
        : largest.TryGetValue(kind, out int own) ? own : kind != "page" && largest.TryGetValue("layer", out int any) ? any : int.MaxValue;

    // The last number an element of the kind is given
    private static int Limit(NumberRule? rule, string kind) => Math.Min(Largest, Last(rule, kind));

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
                    if (ids[kind] is not JsonValue value || value.GetValueKind() != JsonValueKind.Number) continue;
                    var those = Taken(name, kind);
                    int? own = Number(value);
                    if (keep && (own is not { } kept || those.Add(kept))) continue;
                    int last = Limit(ProjectSetup.Current.Numbers.FirstOrDefault(rule => rule.Integration == name && rule.Name == kind), KindOf(copy));
                    int id = Free(those, own ?? last, last, kind);
                    ids[kind] = id;
                    those.Add(id);
                }
        }

        // The numbers an element is to have and has not: the lowest free ones. A wrong one stays: it is for a person to change.
        public void Make(JsonObject element)
        {
            foreach (var rule in Missing(element))
            {
                var those = Taken(rule.Integration, rule.Name);
                int last = Limit(rule, KindOf(element)), id = Free(those, last, last, rule.Name);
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
        private static int Free(HashSet<int> those, int from, int last, string kind)
        {
            for (int step = 1; step <= last; step++)
                if (((long)from - 1 + step) % last + 1 is var id && !those.Contains((int)id)) return (int)id;
            throw new InvalidOperationException($"No free {kind} in 1–{last}.");
        }
    }

    private static string KindOf(JsonObject element) => element["kind"]?.GetValue<string>() ?? "page";

    // The numbers of this program an element of its kind must have and has not
    private static List<NumberRule> Missing(JsonObject element)
    {
        var rules = ProjectSetup.Current.Numbers;
        if (rules.Count == 0) return [];
        string kind = KindOf(element);
        return [.. rules.Where(rule => (rule.Kinds.Contains(kind) || (kind != "page" && rule.Kinds.Contains("layer"))) &&
            (element[Field]?[rule.Integration]?[Ids] is not { } ids || (ids is JsonObject own && own[rule.Name] is null)))];
    }

    public static bool Lacks(JsonObject element) => Missing(element).Count > 0;
}

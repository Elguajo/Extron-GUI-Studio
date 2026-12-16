using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

public sealed record LayerCopy(StudioDocument Document, string Key);

public sealed class StudioDocument
{
    private const string Legacy = "extron-studio/1";
    private const string Interactive = "extron-studio/2";
    private readonly JsonObject data;
    public BehaviorGraph? Behavior { get; }

    private StudioDocument(JsonObject data, bool interactive)
    {
        this.data = data;
        if (interactive) Behavior = new BehaviorGraph(data);
    }

    public static StudioDocument Read(string json)
    {
        var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
            as JsonObject ?? throw new InvalidDataException("Expected a JSON object.");
        bool interactive = false;
        if (root.ContainsKey("schema"))
        {
            string? schema = root["schema"]?.GetValue<string>();
            if (schema is not (Legacy or Interactive) || root.Count != 2)
                throw new InvalidDataException("Unsupported Studio document version or envelope.");
            interactive = schema == Interactive;
            root = root["document"] as JsonObject ?? throw new InvalidDataException("Missing document.");
        }
        string[] fields = interactive
            ? ["profile", "name", "startPage", "pages", "popups", "links"]
            : ["profile", "name", "page", "layers"];
        if (root.Count != fields.Length || !fields.All(root.ContainsKey) ||
            (!interactive && (root["page"] is not JsonObject || root["layers"] is not JsonArray)) ||
            string.IsNullOrWhiteSpace(root["name"]?.GetValue<string>()) ||
            string.IsNullOrWhiteSpace(root["profile"]?.GetValue<string>()))
            throw new InvalidDataException("Invalid Studio document fields.");
        return new StudioDocument(root, interactive);
    }

    public JsonObject Snapshot() => data.DeepClone().AsObject();

    public StudioDocument WithLinks(IEnumerable<VisualLink> links)
    {
        var updated = Snapshot();
        if (Behavior is null)
        {
            var screen = new JsonObject();
            foreach (var field in new[] { "page", "layers" })
            {
                updated.Remove(field, out var value);
                screen[field] = value;
            }
            updated["startPage"] = screen["page"]!["key"]?.DeepClone();
            updated["pages"] = new JsonArray(screen);
            updated["popups"] = new JsonArray();
        }
        updated["links"] = BehaviorGraph.Encode(links);
        return new StudioDocument(updated, true);
    }

    // Like PopkaStudio's duplicate: the copy follows the original, shifted by 12 px, named "... copy".
    // Unlike PopkaStudio, links stay keyed to the original, so the copy runs no actions until linked.
    public LayerCopy DuplicateLayer(string key)
    {
        var updated = Snapshot();
        List<JsonObject> screens = Behavior is null
            ? [updated]
            : updated["pages"]!.AsArray().Concat(updated["popups"]!.AsArray()).Select(s => s!.AsObject()).ToList();
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var objects = new HashSet<int>();
        var controls = new HashSet<int>();
        JsonArray? owner = null;
        int index = -1;
        foreach (var screen in screens)
        {
            var layers = screen["layers"]!.AsArray();
            foreach (var node in new[] { screen["page"] }.Concat(layers))
            {
                if (node?["key"]?.GetValue<string>() is { } id) keys.Add(id);
                if (node?["objectId"] is JsonValue objectId) objects.Add(objectId.GetValue<int>());
                if (node?["controlId"] is JsonValue controlId) controls.Add(controlId.GetValue<int>());
                if (node != screen["page"] && node?["key"]?.GetValue<string>() == key)
                    (owner, index) = (layers, layers.IndexOf(node));
            }
        }
        if (owner is null) throw new InvalidOperationException($"Unknown layer '{key}'.");

        var copy = owner[index]!.DeepClone().AsObject();
        string copyKey = Enumerable.Range(2, int.MaxValue - 2).Select(n => $"{key}-{n}").First(k => !keys.Contains(k));
        copy["key"] = copyKey;
        copy["name"] = $"{copy["name"]?.GetValue<string>()} copy";
        copy["objectId"] = Allocate(objects, copy["objectId"], "Object ID");
        if (copy["controlId"] is not null) copy["controlId"] = Allocate(controls, copy["controlId"], "Control ID");
        if (copy["rect"] is JsonArray { Count: 4 } rect)
            for (int i = 0; i < 2; i++) rect[i] = rect[i]!.GetValue<int>() + 12;
        owner.Insert(index + 1, copy);
        return new(new StudioDocument(updated, Behavior is not null), copyKey);
    }

    // EXUI/5 addresses IDs 1–65535. Search upward from the original, then wrap, so copies stay near it.
    private static int Allocate(HashSet<int> used, JsonNode? original, string field)
    {
        const int Max = 65535;
        int start = original?.GetValue<int>() ?? throw new InvalidDataException($"Layer has no {field}.");
        for (int step = 1; step < Max; step++)
        {
            int id = (start - 1 + step) % Max + 1;
            if (!used.Contains(id)) return id;
        }
        throw new InvalidOperationException($"No free {field} in 1–{Max}.");
    }

    public string Serialize() => new JsonObject
    {
        ["schema"] = Behavior is null ? Legacy : Interactive,
        ["document"] = Snapshot()
    }.ToJsonString();
}

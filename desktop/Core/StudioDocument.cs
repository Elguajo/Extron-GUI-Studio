using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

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

    public string Serialize() => new JsonObject
    {
        ["schema"] = Behavior is null ? Legacy : Interactive,
        ["document"] = Snapshot()
    }.ToJsonString();
}

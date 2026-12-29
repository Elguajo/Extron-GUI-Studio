using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// The subset of version 5 that the current document model can edit without losing project data.
internal static class Jilo5
{
    internal const string Schema = "jilo/5";

    internal static JsonObject ToV4(JsonObject root, out ComponentLibrary? components)
    {
        Fields(root, "schema", "metadata", "document", "library", "logic", "editor", "integrations");
        if (Text(root["schema"]) != Schema) throw Unsupported("schema");
        var metadata = Object(root["metadata"], "metadata");
        Fields(metadata, "name", "id", "author", "description", "createdAt", "modifiedAt");
        if (metadata.Any(field => Text(field.Value) is null) || string.IsNullOrWhiteSpace(Text(metadata["name"])))
            throw Unsupported("metadata");

        // Read owns this parsed tree. Only the document is normalized, not its metadata.
        var document = Object(Take(root, "document"), "document");
        if (document.ContainsKey("name") || document.ContainsKey("resources") || document.ContainsKey(Integrations.Field))
            throw Unsupported("document");
        document["name"] = metadata["name"]!.DeepClone();

        var library = Section(root, "library");
        Fields(library, "assets", "styles", "components", "variables");
        components = ComponentLibrary.Read(library);
        Empty(library, "variables");
        if (library.ContainsKey("assets") && library["assets"] is not JsonArray) throw Unsupported("assets");
        var assets = library["assets"] as JsonArray ?? [];
        if (document.ContainsKey("pages")) document["resources"] = assets.DeepClone();
        else if (assets.Count > 0) throw Unsupported("assets");

        Empty(root, "logic");
        var editor = Section(root, "editor");
        Fields(editor, "layout", "guides");
        Empty(editor, "guides");
        var layout = Section(editor, "layout");
        var pages = Pages(document, components, reading: true);
        foreach (var page in pages.Values)
            if (page.ContainsKey(DocumentRules.Place)) throw Unsupported(DocumentRules.Place);
        foreach (var (key, position) in layout)
        {
            if (!pages.TryGetValue(key, out var page) || position is not JsonObject { Count: 2 } point ||
                !point.ContainsKey("x") || !point.ContainsKey("y"))
                throw Unsupported("layout");
            page[DocumentRules.Place] = new JsonArray(point["x"]?.DeepClone(), point["y"]?.DeepClone());
            DocumentRules.CheckPlace(page);
        }
        if (root.ContainsKey(Integrations.Field)) document[Integrations.Field] = root[Integrations.Field]?.DeepClone();
        IntegrationBindings.Check(document);
        return new JsonObject { ["schema"] = "jilo/4", ["document"] = document };
    }

    internal static JsonObject FromV4(JsonObject root, ComponentLibrary? components)
    {
        Fields(root, "schema", "document");
        if (Text(root["schema"]) != "jilo/4") throw Unsupported("schema");
        // Envelope supplies a fresh snapshot, never a frame shared with another edit.
        var document = Object(Take(root, "document"), "document");
        IntegrationBindings.Check(document);
        var metadata = new JsonObject { ["name"] = Take(document, "name") };
        if (string.IsNullOrWhiteSpace(Text(metadata["name"]))) throw Unsupported("name");
        var library = new JsonObject { ["assets"] = Take(document, "resources") ?? new JsonArray() };
        components?.Write(library);
        var layout = new JsonObject();
        foreach (var (key, page) in Pages(document, components, reading: false))
        {
            DocumentRules.CheckPlace(page);
            if (Take(page, DocumentRules.Place) is JsonArray place)
                layout[key] = new JsonObject { ["x"] = place[0]?.DeepClone(), ["y"] = place[1]?.DeepClone() };
        }
        var result = new JsonObject
        {
            ["schema"] = Schema,
            ["metadata"] = metadata,
            ["document"] = document,
            ["library"] = library,
            ["editor"] = new JsonObject { ["layout"] = layout }
        };
        if (document.ContainsKey(Integrations.Field)) result[Integrations.Field] = Take(document, Integrations.Field);
        return result;
    }

    private static Dictionary<string, JsonObject> Pages(JsonObject document, ComponentLibrary? components, bool reading)
    {
        var pages = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        var keys = components is not null ? new HashSet<string>(StringComparer.Ordinal) : null;
        IEnumerable<JsonNode?> screens = [document];
        if (document.ContainsKey("pages"))
        {
            if (document["pages"] is not JsonArray || document["popups"] is not JsonArray) throw Unsupported("screens");
            screens = DocumentRules.Screens(document);
        }
        foreach (var screen in screens)
        {
            if (screen is not JsonObject item || item["page"] is not JsonObject page ||
                Text(page["key"]) is not { } key || !pages.TryAdd(key, page))
                throw Unsupported("screen key");
            if (keys is not null && !keys.Add(key)) throw Unsupported("screen key");
            if (item["layers"] is not JsonArray layers) throw Unsupported("layers");
            foreach (var layer in layers)
            {
                if (layer is not JsonObject instance) throw Unsupported("layer");
                if (keys is not null && (Text(instance["key"]) is not { } id || !DocumentRules.IsKey(id) || !keys.Add(id)))
                    throw Unsupported("layer key");
                if (instance.ContainsKey("component"))
                {
                    if (components is null) throw Unsupported("component");
                    if (reading) components.ReadInstance(instance);
                    else components.WriteInstance(instance);
                }
                else if (instance.ContainsKey("overrides")) throw Unsupported("overrides");
            }
        }
        return pages;
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static JsonNode? Take(JsonObject owner, string field)
    {
        owner.Remove(field, out var value);
        return value;
    }

    private static JsonObject Object(JsonNode? node, string field) => node as JsonObject ?? throw Unsupported(field);

    private static JsonObject Section(JsonObject owner, string field) => owner.ContainsKey(field) ? Object(owner[field], field) : new();

    private static void Fields(JsonObject owner, params string[] allowed)
    {
        foreach (var field in owner)
            if (!allowed.Contains(field.Key)) throw Unsupported(field.Key);
    }

    private static void Empty(JsonObject owner, string field)
    {
        if (owner.ContainsKey(field) && owner[field] is not (JsonObject { Count: 0 } or JsonArray { Count: 0 }))
            throw Unsupported(field);
    }

    private static InvalidDataException Unsupported(string field) => new($"Unsupported or invalid version 5 project field '{field}'.");
}

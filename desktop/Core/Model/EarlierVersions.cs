using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// All that the editor knows of projects of earlier versions, in one place: the step from each to version 4 (docs/schema-4.ru.md).
// It works on the JSON in memory, before a Document is made; what is not as it should be is left for the checks to name.
// Nothing outside reads a former format, so a later version adds its step here and the rest knows the newest one alone.
//
// Versions 1 to 3 were written by Extron GUI Studio up to 0.4.2, the editor this one comes from, under a schema of its own,
// and by the first versions of Jilo. In both every element had the numbers of one device maker and every project an Offline
// Page. Extron's names stand here for that reason alone.
internal static class EarlierVersions
{
    public static readonly string StudioFamily = "extron-studio/";
    public const int StudioLatest = 3;

    private const string Maker = "extron", OfflineName = "Offline Page";
    private static readonly string[] Numbers = ["objectId", "controlId"];

    // The number the Offline Page of every new project had
    private static readonly JsonObject MadeOffline = JsonNode.Parse("""{ "extron": { "ids": { "objectId": 65535 } } }""")!.AsObject();

    // The touch panels Studio's projects named by the key alone. The core does not have them.
    private static readonly Dictionary<string, CanvasSize> Panels = new(StringComparer.Ordinal)
    {
        ["tlp-pro-1025m"] = new(1280, 800), ["tlp-pro-300m-portrait"] = new(320, 480)
    };

    // Versions 1 to 3 to version 4
    public static void Convert(JsonObject project)
    {
        IEnumerable<JsonNode?> screens = project.ContainsKey("page") ? [project] : [.. project["pages"] as JsonArray ?? [], .. project["popups"] as JsonArray ?? [], project["offline"]];
        foreach (var screen in screens.OfType<JsonObject>())
            foreach (var element in (screen["layers"] as JsonArray ?? []).Prepend(screen["page"]).OfType<JsonObject>()) MoveNumbers(element);
        DropBareOffline(project);
        WritePanel(project);
    }

    // The numbers stood on the elements themselves
    private static void MoveNumbers(JsonObject element)
    {
        var ids = new JsonObject();
        foreach (string field in Numbers)
        {
            var id = element[field];
            element.Remove(field);
            if (id is not null) ids[field] = id;
        }
        if (ids.Count > 0) element[Integrations.Field] = new JsonObject { [Maker] = new JsonObject { [Integrations.Ids] = ids } };
    }

    // Every project had the Offline Page. One that is off, empty and as it was made says nothing.
    private static void DropBareOffline(JsonObject project)
    {
        if (project["offline"] is JsonObject offline && offline["enabled"]?.GetValueKind() == JsonValueKind.False && offline["layers"] is JsonArray { Count: 0 } &&
            offline["page"] is JsonObject page && page["name"] is JsonValue name && name.TryGetValue(out string? called) && called == OfflineName &&
            page.All(field => field.Key is "key" or "name" || (field.Key == Integrations.Field && JsonNode.DeepEquals(field.Value, MadeOffline))))
            project.Remove("offline");
    }

    // A panel is written with its size, as every preset the core does not have. The first version had no envelope to
    // tell whose it is, so the panel's name alone says it.
    private static void WritePanel(JsonObject project)
    {
        if (project["profile"] is not JsonValue value || !value.TryGetValue(out string? panel) || !Panels.TryGetValue(panel, out var size)) return;
        project.Remove("profile");
        project.Insert(0, "canvas", new JsonObject { ["width"] = size.Width, ["height"] = size.Height, ["preset"] = panel });
    }

    // Version 4 kept the rules of the numbers in the project until 0.5.0. This program goes by its own, so what is written of
    // them there is dropped; those of an integration it does not know stay, as everything of it does.
    public static void DropRules(JsonObject project)
    {
        const string rules = "numbers";
        if (project[Integrations.Field] is not JsonObject all) return;
        foreach (string name in ProjectSetup.Current.Numbers.Select(rule => rule.Integration).Distinct())
        {
            if (all[name] is not JsonObject one || !one.Remove(rules)) continue;
            if (one.Count == 0) all.Remove(name);
        }
        if (all.Count == 0) project.Remove(Integrations.Field);
    }
}

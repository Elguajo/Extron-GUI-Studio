using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core.Agent;

public enum CommandEffect { Edit, Delete }

// One edit an agent may ask for: its name, what it does and the JSON Schema of its fields.
public sealed record CommandInfo(string Name, string Summary, CommandEffect Effect, JsonObject Parameters);

// The edits agents may make (04-004, docs/research/agents). Every channel uses this one list: the MCP server,
// a command line, the built-in assistant of v3.0 and the tests. Each operation calls the same StudioDocument method
// as the editor, so the document's own checks apply; nothing here writes the document's JSON directly.
// Object and Control IDs are always given by the core, never by the agent.
public static class StudioCommands
{
    private const string LayerField = "The layer's key, as studio_overview lists it.";

    public static readonly IReadOnlyList<CommandInfo> Operations =
    [
        new("addPage", "Adds a page at the end with the next free key and Object ID. Result: key.", CommandEffect.Edit,
            Schema(("name", "string", "The page name, unique among screens."))),
        new("setStartPage", "Makes a page the one the panel starts on.", CommandEffect.Edit,
            Schema(("page", "string", "A page key (not a popup)."))),
        new("setOfflinePage", "Switches the Offline Page on or off.", CommandEffect.Edit,
            Schema(("enabled", "boolean", "Whether the panel shows the Offline Page when it loses the controller."))),
        new("moveLayer", "Shifts a layer by dx, dy panel pixels.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("dx", "integer", "Pixels to the right."), ("dy", "integer", "Pixels down."))),
        new("placeLayer", "Puts a layer's top-left corner at x, y; its size stays.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("x", "integer", "Left edge in panel pixels."), ("y", "integer", "Top edge in panel pixels."))),
        new("reorderLayer", "Puts a layer just above or below another layer of the same screen.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("target", "string", "The layer to place it next to."),
                ("above", "boolean", "true: in front of target; false: behind it."))),
        new("moveLayerToScreen", "Moves a layer to another screen, keeping its key, IDs and links.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("screen", "string", "The target page or popup key."),
                ("index", "integer", "Its place in the target screen, 0 = backmost."))),
        new("duplicateLayer", "Copies a layer 12 px lower right with new IDs; the copy has no links. Result: key.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField))),
        new("deleteLayer", "Deletes a layer together with the links that start at it.", CommandEffect.Delete,
            Schema(("layer", "string", LayerField))),
        new("addLink", "Adds an action to a button: go to a page, show or hide a popup. Result: key.", CommandEffect.Edit,
            Schema(("source", "string", "The button's key."), ("event", "string", "press or release."),
                ("action", "string", "navigate (target: page), showPopup or hidePopup (target: popup)."),
                ("target", "string", "The page or popup key."))),
        new("removeLink", "Removes one link by its key.", CommandEffect.Delete,
            Schema(("link", "string", "The link's key."))),
    ];

    public static CommandInfo? Find(string name) => Operations.FirstOrDefault(op => op.Name == name);

    // Runs the operations in order on a copy: all of them apply or none. "$N" in a string field means the key
    // operation N returned, so one batch can add a page and link a button to it.
    public static (StudioDocument Document, JsonArray Results) ApplyAll(StudioDocument document, JsonArray operations)
    {
        if (operations.Count == 0) throw new InvalidOperationException("No operations.");
        var results = new JsonArray();
        for (int i = 0; i < operations.Count; i++)
        {
            try
            {
                if (operations[i] is not JsonObject op) throw new InvalidOperationException("Expected an object.");
                (document, var result) = Apply(document, Resolve(op, results));
                results.Add(result);
            }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or OverflowException or FormatException)
            {
                throw new InvalidOperationException($"Operation {i}: {ex.Message} Nothing was changed.", ex);
            }
        }
        return (document, results);
    }

    public static (StudioDocument Document, JsonObject Result) Apply(StudioDocument document, JsonObject op)
    {
        string name = op["op"] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>()
            : throw new InvalidOperationException("Missing \"op\".");
        var info = Find(name) ?? throw new InvalidOperationException(
            $"Unknown op '{name}'. Known: {string.Join(", ", Operations.Select(o => o.Name))}.");
        var fields = info.Parameters["properties"]!.AsObject();
        foreach (var (field, _) in op)
            if (field != "op" && !fields.ContainsKey(field)) throw new InvalidOperationException($"{name}: unknown field '{field}'.");

        JsonObject Done(string? key = null) => key is null ? new() { ["op"] = name } : new() { ["op"] = name, ["key"] = key };
        switch (name)
        {
            case "addPage":
                var page = document.AddPage(Text(op, "name"));
                return (page.Document, Done(page.Key));
            case "setStartPage":
                return (document.WithStartPage(Text(op, "page")), Done());
            case "setOfflinePage":
                return (document.WithOfflinePage(Flag(op, "enabled")), Done());
            case "moveLayer":
                return (document.MoveLayer(Text(op, "layer"), Number(op, "dx"), Number(op, "dy")), Done());
            case "placeLayer":
            {
                string key = Text(op, "layer");
                var rect = Rect(document, key);
                return (document.MoveLayer(key, checked(Number(op, "x") - rect[0]!.GetValue<int>()), checked(Number(op, "y") - rect[1]!.GetValue<int>())), Done());
            }
            case "reorderLayer":
                return (document.ReorderLayer(Text(op, "layer"), Text(op, "target"), Flag(op, "above")), Done());
            case "moveLayerToScreen":
                return (document.MoveLayerToScreen(Text(op, "layer"), Text(op, "screen"), Number(op, "index")), Done());
            case "duplicateLayer":
                var copy = document.DuplicateLayer(Text(op, "layer"));
                return (copy.Document, Done(copy.Key));
            case "deleteLayer":
                return (document.DeleteLayer(Text(op, "layer")), Done());
            case "addLink":
                return AddLink(document, op, Done);
            default: // removeLink
            {
                var graph = Graph(document, name);
                string key = Text(op, "link");
                if (graph.Links.All(link => link.Key != key)) throw new InvalidOperationException($"Unknown link '{key}'.");
                return (document.WithLinks(graph.Links.Where(link => link.Key != key)), Done());
            }
        }
    }

    // The core keeps a link whose end went missing, for repair; an agent may not create one.
    private static (StudioDocument, JsonObject) AddLink(StudioDocument document, JsonObject op, Func<string?, JsonObject> done)
    {
        var graph = Graph(document, "addLink");
        var trigger = Text(op, "event") switch
        {
            "press" => ControlEvent.Press,
            "release" => ControlEvent.Release,
            var other => throw new InvalidOperationException($"Unknown event '{other}': press or release.")
        };
        var action = Text(op, "action") switch
        {
            "navigate" => StudioAction.Navigate,
            "showPopup" => StudioAction.ShowPopup,
            "hidePopup" => StudioAction.HidePopup,
            var other => throw new InvalidOperationException($"Unknown action '{other}': navigate, showPopup or hidePopup.")
        };
        var taken = new HashSet<string>(graph.Links.Select(link => link.Key), StringComparer.Ordinal);
        foreach (var screen in StudioRules.Screens(document.Snapshot()))
        {
            taken.Add(screen["page"]!["key"]!.GetValue<string>());
            foreach (var layer in screen["layers"]!.AsArray()) taken.Add(layer!["key"]!.GetValue<string>());
        }
        string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"link-{n}").First(k => !taken.Contains(k));
        var updated = document.WithLinks([.. graph.Links, new VisualLink(key, Text(op, "source"), trigger, action, Text(op, "target"))]);
        if (updated.Behavior!.Issues.FirstOrDefault(issue => issue.LinkKey == key) is { } broken)
            throw new InvalidOperationException(broken.Field == "source"
                ? $"'{broken.MissingOrInvalidKey}' is not a button."
                : $"'{broken.MissingOrInvalidKey}' is not a {(action == StudioAction.Navigate ? "page" : "popup")}.");
        return (updated, done(key));
    }

    // ---------- Reading ----------

    // What an agent reads before editing: screens with their layers, links and problems, keys first.
    public static JsonObject Overview(StudioDocument document)
    {
        var data = document.Snapshot();
        bool interactive = document.Behavior is not null;
        var screens = new JsonArray();
        foreach (var (screen, kind) in Screens(data))
        {
            var page = screen["page"]!;
            var layers = new JsonArray();
            foreach (var layer in screen["layers"]!.AsArray())
            {
                var item = new JsonObject
                {
                    ["key"] = layer!["key"]?.DeepClone(), ["kind"] = layer["kind"]?.DeepClone(),
                    ["name"] = layer["name"]?.DeepClone(), ["rect"] = layer["rect"]?.DeepClone(),
                    ["objectId"] = layer["objectId"]?.DeepClone()
                };
                if (layer["controlId"] is { } control) item["controlId"] = control.DeepClone();
                layers.Add(item);
            }
            screens.Add(new JsonObject
            {
                ["key"] = page["key"]?.DeepClone(), ["name"] = page["name"]?.DeepClone(), ["kind"] = kind,
                ["objectId"] = page["objectId"]?.DeepClone(), ["layers"] = layers
            });
        }
        var result = new JsonObject
        {
            ["name"] = data["name"]?.DeepClone(), ["profile"] = data["profile"]?.DeepClone(),
            ["size"] = new JsonObject { ["width"] = document.Size.Width, ["height"] = document.Size.Height },
            ["schema"] = interactive ? "extron-studio/2" : "extron-studio/1",
            ["startPage"] = interactive ? document.Behavior!.StartPage : screens[0]!["key"]!.DeepClone(),
            ["screens"] = screens,
            ["links"] = interactive ? BehaviorGraph.Encode(document.Behavior!.Links) : new JsonArray(),
            ["issues"] = Check(document)
        };
        if (interactive) result["offlinePage"] = data["offline"]!["enabled"]!.DeepClone();
        return result;
    }

    // One layer with all its fields: states, colours, text.
    public static JsonObject Layer(StudioDocument document, string key)
    {
        foreach (var (screen, _) in Screens(document.Snapshot()))
            foreach (var layer in screen["layers"]!.AsArray())
                if (layer?["key"]?.GetValue<string>() == key)
                    return new JsonObject { ["screen"] = screen["page"]!["key"]!.DeepClone(), ["layer"] = layer.DeepClone() };
        throw new InvalidOperationException($"Unknown layer '{key}'.");
    }

    // What needs fixing before Try or export, tied to a key and a field. Export runs its own full check.
    public static JsonArray Check(StudioDocument document)
    {
        var issues = new JsonArray();
        foreach (var issue in document.Behavior?.Issues ?? [])
            issues.Add(new JsonObject
            {
                ["severity"] = "error", ["link"] = issue.LinkKey, ["field"] = issue.Field,
                ["message"] = $"Link '{issue.LinkKey}': {issue.Field} '{issue.MissingOrInvalidKey}' is missing or of the wrong kind. Try is blocked."
            });
        if (document.Behavior is null)
            issues.Add(new JsonObject
            {
                ["severity"] = "info",
                ["message"] = "Single-screen Studio/1 document: pages, the start page, the Offline Page and links need Studio/2."
            });
        foreach (var (screen, _) in Screens(document.Snapshot()))
            foreach (var layer in screen["layers"]!.AsArray())
            {
                if (layer?["rect"] is not JsonArray { Count: 4 } r) continue;
                int x = r[0]!.GetValue<int>(), y = r[1]!.GetValue<int>(), w = r[2]!.GetValue<int>(), h = r[3]!.GetValue<int>();
                if (x < 0 || y < 0 || x + w > document.Size.Width || y + h > document.Size.Height)
                    issues.Add(new JsonObject
                    {
                        ["severity"] = "warning", ["layer"] = layer["key"]!.DeepClone(), ["field"] = "rect",
                        ["message"] = $"Layer '{layer["key"]}' goes outside the {document.Size.Width} × {document.Size.Height} panel."
                    });
            }
        return issues;
    }

    // What a batch changes, for a dry run and for the answer after it applied: layers added, removed, moved,
    // changed; screens; links; start page. Keys, not positions in arrays, tell old from new.
    public static JsonArray Describe(StudioDocument before, StudioDocument after)
    {
        var changes = new JsonArray();
        var a = before.Snapshot();
        var b = after.Snapshot();
        var oldLayers = Layers(a);
        var newLayers = Layers(b);
        var oldScreens = Screens(a).ToDictionary(s => s.Screen["page"]!["key"]!.GetValue<string>(), s => s.Screen);
        var newScreens = Screens(b).ToDictionary(s => s.Screen["page"]!["key"]!.GetValue<string>(), s => s.Screen);

        foreach (var (key, screen) in newScreens.Where(s => !oldScreens.ContainsKey(s.Key)))
            changes.Add(Change("screenAdded", key, $"Screen '{screen["page"]!["name"]}' added."));
        foreach (var (key, _) in oldScreens.Where(s => !newScreens.ContainsKey(s.Key)))
            changes.Add(Change("screenRemoved", key, $"Screen '{key}' removed."));
        foreach (var (key, (screen, layer)) in newLayers)
        {
            if (!oldLayers.TryGetValue(key, out var old))
            {
                changes.Add(Change("layerAdded", key, $"Layer '{key}' added on '{screen}' at {layer["rect"]?.ToJsonString()}.",
                    ("objectId", layer["objectId"]), ("controlId", layer["controlId"])));
                continue;
            }
            if (old.Screen != screen) changes.Add(Change("layerMovedToScreen", key, $"Layer '{key}' moved from '{old.Screen}' to '{screen}'."));
            if (!JsonNode.DeepEquals(old.Layer["rect"], layer["rect"]))
                changes.Add(Change("layerMoved", key, $"Layer '{key}' rect {old.Layer["rect"]?.ToJsonString()} → {layer["rect"]?.ToJsonString()}."));
            var rest = layer.DeepClone().AsObject();
            var oldRest = old.Layer.DeepClone().AsObject();
            rest.Remove("rect");
            oldRest.Remove("rect");
            if (!JsonNode.DeepEquals(rest, oldRest)) changes.Add(Change("layerChanged", key, $"Layer '{key}' properties changed."));
        }
        foreach (var key in oldLayers.Keys.Where(k => !newLayers.ContainsKey(k)))
            changes.Add(Change("layerRemoved", key, $"Layer '{key}' removed."));
        foreach (var (key, screen) in newScreens.Where(s => oldScreens.ContainsKey(s.Key)))
        {
            static IEnumerable<string?> Order(JsonObject s) => s["layers"]!.AsArray().Select(l => l?["key"]?.GetValue<string>());
            var common = Order(oldScreens[key]).Where(k => Order(screen).Contains(k));
            if (!common.SequenceEqual(Order(screen).Where(k => Order(oldScreens[key]).Contains(k))))
                changes.Add(Change("layersReordered", key, $"Layer order on '{key}' changed."));
        }

        var oldLinks = (a["links"] as JsonArray ?? new JsonArray()).ToDictionary(l => l!["key"]!.GetValue<string>(), l => l!);
        var newLinks = (b["links"] as JsonArray ?? new JsonArray()).ToDictionary(l => l!["key"]!.GetValue<string>(), l => l!);
        foreach (var (key, link) in newLinks.Where(l => !oldLinks.ContainsKey(l.Key)))
            changes.Add(Change("linkAdded", key, $"Link '{key}': {link["source"]} {link["event"]} → {link["action"]} {link["target"]}."));
        foreach (var key in oldLinks.Keys.Where(k => !newLinks.ContainsKey(k)))
            changes.Add(Change("linkRemoved", key, $"Link '{key}' removed."));
        if (!JsonNode.DeepEquals(a["startPage"], b["startPage"]))
            changes.Add(Change("startPage", b["startPage"]?.GetValue<string>() ?? "", $"Start page is now '{b["startPage"]}'."));
        if (!JsonNode.DeepEquals(a["offline"]?["enabled"], b["offline"]?["enabled"]))
            changes.Add(Change("offlinePage", "offline", $"Offline Page {(b["offline"]!["enabled"]!.GetValue<bool>() ? "on" : "off")}."));
        return changes;
    }

    // ---------- Helpers ----------

    private static JsonObject Change(string kind, string key, string message, params (string Name, JsonNode? Value)[] extra)
    {
        var change = new JsonObject { ["change"] = kind, ["key"] = key, ["message"] = message };
        foreach (var (name, value) in extra)
            if (value is not null) change[name] = value.DeepClone();
        return change;
    }

    private static IEnumerable<(JsonObject Screen, string Kind)> Screens(JsonObject data)
    {
        if (!data.ContainsKey("pages"))
        {
            yield return (data, "page");
            yield break;
        }
        foreach (var page in data["pages"]!.AsArray()) yield return (page!.AsObject(), "page");
        foreach (var popup in data["popups"]!.AsArray()) yield return (popup!.AsObject(), "popup");
        yield return (data["offline"]!.AsObject(), "offline");
    }

    private static Dictionary<string, (string Screen, JsonObject Layer)> Layers(JsonObject data) =>
        Screens(data).SelectMany(s => s.Screen["layers"]!.AsArray().Select(l =>
                (Key: l!["key"]!.GetValue<string>(), Screen: s.Screen["page"]!["key"]!.GetValue<string>(), Layer: l.AsObject())))
            .ToDictionary(x => x.Key, x => (x.Screen, x.Layer), StringComparer.Ordinal);

    private static JsonArray Rect(StudioDocument document, string key) =>
        Layer(document, key)["layer"]!["rect"] as JsonArray is { Count: 4 } rect
            ? rect
            : throw new InvalidOperationException($"Layer '{key}' has no rect.");

    private static BehaviorGraph Graph(StudioDocument document, string op) =>
        document.Behavior ?? throw new InvalidOperationException($"{op} needs a Studio/2 document.");

    private static JsonObject Resolve(JsonObject op, JsonArray results)
    {
        var resolved = op.DeepClone().AsObject();
        foreach (var (field, value) in op)
        {
            if (field == "op" || value is not JsonValue v || v.GetValueKind() != JsonValueKind.String) continue;
            string text = v.GetValue<string>();
            if (!text.StartsWith('$')) continue;
            if (!int.TryParse(text.AsSpan(1), out int n) || n < 0 || n >= results.Count || results[n]?["key"] is not { } key)
                throw new InvalidOperationException($"'{text}' must name an earlier operation that returned a key.");
            resolved[field] = key.DeepClone();
        }
        return resolved;
    }

    private static string Text(JsonObject op, string field) =>
        op[field] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>()
            : throw new InvalidOperationException($"\"{field}\" must be a string.");

    private static int Number(JsonObject op, string field) =>
        op[field] is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue(out int n) ? n
            : op[field] is JsonValue d && d.GetValueKind() == JsonValueKind.Number && d.TryGetValue(out double x) && x == Math.Floor(x) && x is >= int.MinValue and <= int.MaxValue ? (int)x
            : throw new InvalidOperationException($"\"{field}\" must be a whole number.");

    private static bool Flag(JsonObject op, string field) =>
        op[field]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? op[field]!.GetValue<bool>()
            : throw new InvalidOperationException($"\"{field}\" must be true or false.");

    private static JsonObject Schema(params (string Name, string Type, string Description)[] fields)
    {
        var properties = new JsonObject();
        foreach (var (name, type, description) in fields)
            properties[name] = new JsonObject { ["type"] = type, ["description"] = description };
        return new JsonObject
        {
            ["type"] = "object", ["properties"] = properties,
            ["required"] = new JsonArray(fields.Select(f => (JsonNode?)f.Name).ToArray()),
            ["additionalProperties"] = false
        };
    }
}

using System.Globalization;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

public sealed partial class StudioDocument
{
    public LayerCopy AddLayer(string screenKey, string kind, PixelRect rect)
    {
        if (rect.Width < 1 || rect.Height < 1) throw new InvalidOperationException("A control needs a positive size.");
        var updated = Snapshot();
        var screens = Screens(updated);
        var target = screens.FirstOrDefault(s => s["page"]?["key"]?.GetValue<string>() == screenKey)
            ?? throw new InvalidOperationException($"Unknown screen '{screenKey}'.");
        var (keys, objects, controls) = Identities(screens);
        ReserveLinkEnds(keys);
        foreach (var link in Behavior?.Links ?? []) keys.Add(link.Key);
        int n = Enumerable.Range(1, int.MaxValue - 1).First(n => !keys.Contains($"{kind}-{n}"));
        string key = $"{kind}-{n}";
        string title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(kind);
        var layer = new JsonObject
        {
            ["key"] = key, ["kind"] = kind, ["name"] = $"{title} {n}",
            ["objectId"] = FirstAvailable(objects, "Object ID"),
            ["controlId"] = kind is "button" or "slider" ? JsonValue.Create(FirstAvailable(controls, "Control ID")) : null,
            ["rect"] = new JsonArray(rect.X, rect.Y, rect.Width, rect.Height)
        };
        JsonObject Font() => new() { ["family"] = "Arial", ["size"] = 24, ["bold"] = false };
        JsonObject State(string name, string fill) => new()
        {
            ["name"] = name, ["text"] = title, ["fill"] = fill, ["textColor"] = "#F7FAFF", ["textAlign"] = "middle-center"
        };
        switch (kind)
        {
            case "button":
                layer["font"] = Font();
                layer["states"] = new JsonObject { ["normal"] = State("Normal", "#284266"), ["feedback"] = State("Feedback", "#9E223D"), ["pressed"] = State("Pressed", "#3B5780") };
                break;
            case "label":
                layer["text"] = title; layer["textColor"] = DefaultTextColor(target["page"]?["background"]?.GetValue<string>()); layer["textAlign"] = "middle-left"; layer["font"] = Font();
                break;
            case "shape":
                layer["fillColor"] = "#284266";
                layer["native"] = new JsonObject { ["shape"] = "rectangle", ["radius"] = 0, ["strokeColor"] = "#00000000", ["thickness"] = 0 };
                break;
            case "slider":
                layer["orientation"] = "left-to-right"; layer["min"] = 0; layer["max"] = 100; layer["fillColor"] = "#49A6D8";
                layer["native"] = new JsonObject { ["trackColor"] = "#455872", ["trackWidth"] = 12, ["thumbColor"] = "#F7FAFF", ["thumbWidth"] = 26, ["thumbHeight"] = 26, ["thumbType"] = "ellipse", ["radius"] = 6 };
                break;
            default: throw new InvalidOperationException($"Unknown control kind '{kind}'.");
        }
        target["layers"]!.AsArray().Add(layer);
        return new(new StudioDocument(updated, Behavior is not null), key);
    }

    // One action more for a button. The same source, event, action and target again is the link that is there already.
    // Loading keeps a link whose end went missing, for repair; a new link needs both ends.
    public LinkAdded AddLink(string source, ControlEvent trigger, StudioAction action, string target)
    {
        var graph = Behavior ?? throw new InvalidOperationException($"{nameof(AddLink)} needs a Studio/2 document.");
        if (graph.Links.FirstOrDefault(l => l.Source == source && l.Event == trigger && l.Action == action && l.Target == target) is { } same)
            return new(this, same.Key);
        var (taken, _, _) = Identities(Screens(data));
        foreach (var link in graph.Links) taken.Add(link.Key);
        string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"link-{n}").First(k => !taken.Contains(k));
        var updated = WithLinks([.. graph.Links, new VisualLink(key, source, trigger, action, target)]);
        if (updated.Behavior!.Issues.FirstOrDefault(issue => issue.LinkKey == key) is { } broken) throw Unfit(broken, action);
        return new(updated, key);
    }

    // When the button runs the link and what it does; its ends stay. A new action must fit the target. A link that
    // lost an end may still change its event: it keeps waiting for repair.
    public StudioDocument EditLink(string key, ControlEvent trigger, StudioAction action)
    {
        var link = Link(key);
        var updated = WithLinks(Behavior!.Links.Select(l => l == link ? l with { Event = trigger, Action = action } : l));
        if (link.Action != action && updated.Behavior!.Issues.FirstOrDefault(issue => issue.LinkKey == key && issue.Field == "target") is { } broken)
            throw Unfit(broken, action);
        return updated;
    }

    public StudioDocument RemoveLink(string key)
    {
        var link = Link(key);
        return WithLinks(Behavior!.Links.Where(l => l != link));
    }

    private VisualLink Link(string key) => (Behavior ?? throw new InvalidOperationException("Links need a Studio/2 document."))
        .Links.FirstOrDefault(link => link.Key == key) ?? throw new InvalidOperationException($"Unknown link '{key}'.");

    private static InvalidOperationException Unfit(LinkIssue issue, StudioAction action) => new(issue.Field == "source"
        ? $"'{issue.MissingOrInvalidKey}' is not a button."
        : $"'{issue.MissingOrInvalidKey}' is not a {(action == StudioAction.Navigate ? "page" : "popup")}.");

    private static int FirstAvailable(HashSet<int> used, string field) => Enumerable.Range(1, 65535).FirstOrDefault(n => !used.Contains(n)) is int id && id > 0
        ? id : throw new InvalidOperationException($"No free {field} in 1–65535.");

    private static string DefaultTextColor(string? background)
    {
        if (background is { Length: 7 or 9 } && uint.TryParse(background[^6..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint rgb))
        {
            double brightness = ((rgb >> 16) & 255) * 0.299 + ((rgb >> 8) & 255) * 0.587 + (rgb & 255) * 0.114;
            if (brightness < 128) return "#F7FAFF";
        }
        return "#172033";
    }

    // The inspector edits known fields of a layer or screen, preserving keys and unrelated native data.
    public StudioDocument WithProperty(string key, string field, string value, bool screen = false)
    {
        var updated = Snapshot();
        var screens = Screens(updated);
        var node = screen ? (screens.FirstOrDefault(s => s["page"]?["key"]?.GetValue<string>() == key)
                ?? throw new InvalidOperationException($"Unknown screen '{key}'."))["page"]!.AsObject()
            : GetLayer();
        JsonObject GetLayer() { var (layers, index) = FindLayer(screens, key); return layers[index]!.AsObject(); }

        string[] parts = field.Split('.');
        JsonObject parent = node;
        foreach (var part in parts[..^1]) parent = parent[part] as JsonObject ?? throw new InvalidOperationException($"Missing property '{field}'.");
        string member = parts[^1];
        // Only the screen background may be added when absent; all other fields belong to an existing control.
        if (!parent.ContainsKey(member) && !(screen && field == "background")) throw new InvalidOperationException($"Missing property '{field}'.");
        string trimmed = value.Trim();
        JsonNode parsed;
        if (field == "name")
        {
            if (trimmed.Length == 0 || (screen && (node["name"]?.GetValue<string>() == StudioRules.OfflineName ||
                screens.Any(s => s["page"]?["key"]?.GetValue<string>() != key && string.Equals(s["page"]?["name"]?.GetValue<string>(), trimmed, StringComparison.OrdinalIgnoreCase)))))
                throw new InvalidOperationException("Enter a unique, nonempty screen name or a nonempty layer name.");
            parsed = JsonValue.Create(trimmed);
        }
        else if (member is "background" or "textColor" or "fillColor" or "fill" or "strokeColor" or "trackColor" or "thumbColor")
        {
            string color = trimmed.StartsWith('#') ? trimmed : "#" + trimmed;
            if (color.Length is not (7 or 9) || !color[1..].All(Uri.IsHexDigit)) throw new InvalidOperationException("Enter a color as #RRGGBB or #AARRGGBB.");
            parsed = JsonValue.Create(color.ToUpperInvariant());
        }
        else if (field == "controlId")
        {
            if (node[member] is null || !int.TryParse(trimmed, out int id) || id is < 1 or > 65535 ||
                screens.SelectMany(s => s["layers"]!.AsArray()).Any(l => l?["key"]?.GetValue<string>() != key && l?[member]?.GetValue<int>() == id))
                throw new InvalidOperationException("Enter an unused Control ID from 1 to 65535.");
            parsed = JsonValue.Create(id);
        }
        else if (member is "radius" or "thickness" or "size" or "min" or "max")
        {
            if (!int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ||
                (member is "radius" or "thickness" && number < 0) || (member == "size" && number <= 0) ||
                (member == "min" && number >= node["max"]!.GetValue<int>()) || (member == "max" && number <= node["min"]!.GetValue<int>()))
                throw new InvalidOperationException($"Invalid value for {field}.");
            parsed = JsonValue.Create(number);
        }
        else if (member == "text") parsed = JsonValue.Create(value);
        else throw new InvalidOperationException($"Property '{field}' cannot be edited.");
        parent[member] = parsed;
        return new StudioDocument(updated, Behavior is not null);
    }
}

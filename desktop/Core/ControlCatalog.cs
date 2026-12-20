using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

// What a property of a control takes when it is edited as text
public enum PropertyRule { Text, Color, NotNegative, Positive, RangeStart, RangeEnd }

// The rules of one control kind: its usual size, what a new one holds, what may be edited and what it can do. The kind
// is the same text key the document keeps. The canvas draws it (Canvas/LayerPainters), the window has its icon and
// fields, the export decides what GDL can carry.
public sealed record ControlKind(string Key, int Width, int Height)
{
    // GDL: the processor addresses it by a Control ID
    public bool NeedsControlId { get; init; }
    // Normal, Feedback and Pressed, each with its own text and colours
    public bool HasStates { get; init; }
    // A finger on it presses it and runs its links
    public bool RunsLinks { get; init; }
    // A finger on it sets a value between min and max
    public bool SetsValue { get; init; }
    // What may be edited besides the name and the Control ID, as a path in the layer
    public required IReadOnlyDictionary<string, PropertyRule> Properties { get; init; }
    // Writes the fields of a new control; title is its first text, background the colour behind it
    internal Action<JsonObject, string, string?> Fill { get; init; } = (_, _, _) => { };
}

// Every kind the editor creates (05-008, step 8). A document may hold others: they are kept, moved and drawn as a frame.
public static class ControlCatalog
{
    public static readonly IReadOnlyList<ControlKind> All = [Button(), Label(), Shape(), Slider()];

    // Asked for every layer on every edit, so it allocates nothing
    public static ControlKind? Find(string? key)
    {
        for (int i = 0; i < All.Count; i++)
            if (All[i].Key == key) return All[i];
        return null;
    }

    public static ControlKind Get(string key) => Find(key) ?? throw new InvalidOperationException($"Unknown control kind '{key}'.");

    public static bool RunsLinks(string? key) => Find(key) is { RunsLinks: true };

    private static ControlKind Button() => new("button", 172, 66)
    {
        NeedsControlId = true, HasStates = true, RunsLinks = true,
        Properties = new Dictionary<string, PropertyRule>(StudioRules.Roles.SelectMany(role => new KeyValuePair<string, PropertyRule>[]
        {
            new($"states.{role}.text", PropertyRule.Text), new($"states.{role}.fill", PropertyRule.Color),
            new($"states.{role}.textColor", PropertyRule.Color)
        }))
        { ["font.size"] = PropertyRule.Positive, ["native.radius"] = PropertyRule.NotNegative },
        Fill = (layer, title, _) =>
        {
            JsonObject State(string name, string fill) => new()
            {
                ["name"] = name, ["text"] = title, ["fill"] = fill, ["textColor"] = "#F7FAFF", ["textAlign"] = "middle-center"
            };
            layer["font"] = Font();
            layer["states"] = new JsonObject
            {
                ["normal"] = State("Normal", "#284266"), ["feedback"] = State("Feedback", "#9E223D"), ["pressed"] = State("Pressed", "#3B5780")
            };
        }
    };

    private static ControlKind Label() => new("label", 200, 48)
    {
        Properties = new Dictionary<string, PropertyRule>
        {
            ["text"] = PropertyRule.Text, ["textColor"] = PropertyRule.Color, ["font.size"] = PropertyRule.Positive
        },
        Fill = (layer, title, background) =>
        {
            layer["text"] = title;
            layer["textColor"] = ReadableOn(background);
            layer["textAlign"] = "middle-left";
            layer["font"] = Font();
        }
    };

    private static ControlKind Shape() => new("shape", 160, 100)
    {
        Properties = new Dictionary<string, PropertyRule>
        {
            ["fillColor"] = PropertyRule.Color, ["native.radius"] = PropertyRule.NotNegative,
            ["native.strokeColor"] = PropertyRule.Color, ["native.thickness"] = PropertyRule.NotNegative
        },
        Fill = (layer, _, _) =>
        {
            layer["fillColor"] = "#284266";
            layer["native"] = new JsonObject { ["shape"] = "rectangle", ["radius"] = 0, ["strokeColor"] = "#00000000", ["thickness"] = 0 };
        }
    };

    private static ControlKind Slider() => new("slider", 240, 40)
    {
        NeedsControlId = true, SetsValue = true,
        Properties = new Dictionary<string, PropertyRule>
        {
            ["min"] = PropertyRule.RangeStart, ["max"] = PropertyRule.RangeEnd, ["fillColor"] = PropertyRule.Color,
            ["native.trackColor"] = PropertyRule.Color, ["native.thumbColor"] = PropertyRule.Color, ["native.radius"] = PropertyRule.NotNegative
        },
        Fill = (layer, _, _) =>
        {
            layer["orientation"] = "left-to-right";
            layer["min"] = 0;
            layer["max"] = 100;
            layer["fillColor"] = "#49A6D8";
            layer["native"] = new JsonObject
            {
                ["trackColor"] = "#455872", ["trackWidth"] = 12, ["thumbColor"] = "#F7FAFF", ["thumbWidth"] = 26, ["thumbHeight"] = 26,
                ["thumbType"] = "ellipse", ["radius"] = 6
            };
        }
    };

    private static JsonObject Font() => new() { ["family"] = "Arial", ["size"] = 24, ["bold"] = false };

    // A new label on a dark screen is light, on a light or white one dark
    private static string ReadableOn(string? background)
    {
        if (background is { Length: 7 or 9 } && uint.TryParse(background[^6..], System.Globalization.NumberStyles.HexNumber,
            System.Globalization.CultureInfo.InvariantCulture, out uint rgb))
        {
            double brightness = ((rgb >> 16) & 255) * 0.299 + ((rgb >> 8) & 255) * 0.587 + (rgb & 255) * 0.114;
            if (brightness < 128) return "#F7FAFF";
        }
        return "#172033";
    }
}

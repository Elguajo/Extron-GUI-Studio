using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// What a property of a control takes when it is edited as text
public enum PropertyRule { Text, Color, NotNegative, Positive, RangeStart, RangeEnd }

// One property of a control, described once (05-028): where it is in the layer, what may be typed and how the right card
// names it. Label is a word, the window has it in its language.
public sealed record PropertyField(string Path, string? Label = null, PropertyRule? Rule = null)
{
    // What stands there while the layer has none
    public string? Default { get; init; }
    // A layer may do without it: then it is not edited, and alone it does not make a row
    public bool Optional { get; init; }
    // The label is itself a property, as a state's name; Label stands in for a missing one
    public string? LabelFrom { get; init; }
    // The tooltip's word; the label goes into it
    public string? Tip { get; init; }
    // How true and false read
    public (string True, string False)? Words { get; init; }
}

// Two fields side by side, or one, across the card when Wide; colours make a row of swatches. Needs is a property the row
// follows: it is shown while that one is there, a group of properties, a colour that reads or a number over zero.
public sealed record PropertyRow(PropertyField First, PropertyField? Second = null)
{
    public bool Wide { get; init; }
    public string? Needs { get; init; }
}

public sealed record PropertySection(string Title, params PropertyRow[] Rows)
{
    public string? Needs { get; init; }
    // Edited by an agent, the card has no field for it yet
    public bool Hidden { get; init; }
}

// The rules of one control kind: its usual size, its properties, what a new one holds and what it can do. The kind is the
// same text key the document keeps. The canvas draws it (Canvas/LayerPainters) and makes its tool (Canvas/ToolCatalog),
// the window finds its icon and words by Title and Key, the export decides what GDL can carry.
public sealed record ControlKind(string Key, int Width, int Height, IReadOnlyList<PropertySection> Card)
{
    // "Button": the tool's name and its icon's
    public string Title { get; } = char.ToUpperInvariant(Key[0]) + Key[1..];
    // The letter that chooses its tool in Design
    public required char Shortcut { get; init; }
    // GDL: the processor addresses it by a Control ID
    // Normal, Feedback and Pressed, each with its own text and colours
    public bool HasStates { get; init; }
    // A finger on it presses it and runs its links
    public bool RunsLinks { get; init; }
    // A finger on it sets a value between min and max
    public bool SetsValue { get; init; }
    // What may be edited besides the name and the Control ID, as a path in the layer
    public IReadOnlyDictionary<string, PropertyRule> Properties { get; } = Card.SelectMany(section => section.Rows)
        .SelectMany(row => new[] { row.First, row.Second }).Where(field => field?.Rule is not null).ToDictionary(field => field!.Path, field => field!.Rule!.Value);
    // It is its words and nothing else: a new one is typed at once, and its tool takes one that is there (05-118)
    public bool IsText => Properties.ContainsKey("text");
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

    // The button's state a colour or a text belongs to ("states.feedback.fill"), null for any other field
    public static string? RoleOf(string? field) =>
        field?.Split('.') is ["states", var role, "fill" or "textColor" or "text"] && DocumentRules.Roles.Contains(role) ? role : null;

    // Where the words of a control are that it shows in this state, null for one without words
    public static string? TextField(string? kind, string role) => Find(kind) is not { } known ? null
        : known.IsText ? "text" : known.Properties.ContainsKey($"states.{role}.text") ? $"states.{role}.text" : null;

    private static ControlKind Button() => new("button", 172, 66,
    [
        new("Appearance", new PropertyRow(new("native.radius", "Radius", PropertyRule.NotNegative) { Optional = true })),
        // A state: its colours, then its text
        new("States", [.. DocumentRules.Roles.SelectMany(role => new[]
        {
            new PropertyRow(new($"states.{role}.fill", role, PropertyRule.Color) { LabelFrom = $"states.{role}.name", Tip = "StateFill" },
                new($"states.{role}.textColor", role, PropertyRule.Color) { LabelFrom = $"states.{role}.name", Tip = "StateText" }),
            new PropertyRow(new($"states.{role}.text", role, PropertyRule.Text) { LabelFrom = $"states.{role}.name" })
                { Wide = true, Needs = $"states.{role}.fill" }
        })]),
        TextSection("states.normal.textAlign")
    ])
    {
        Shortcut = 'B', HasStates = true, RunsLinks = true,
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

    private static ControlKind Label() => new("label", 200, 48,
    [
        TextSection("textAlign", new PropertyRow(new("text", "Text", PropertyRule.Text)) { Wide = true }),
        new("Fill", new PropertyRow(new("textColor", Rule: PropertyRule.Color)))
    ])
    {
        Shortcut = 'T',
        Fill = (layer, title, background) =>
        {
            layer["text"] = title;
            layer["textColor"] = ReadableOn(background);
            layer["textAlign"] = "middle-left";
            layer["font"] = Font();
        }
    };

    private static ControlKind Shape() => new("shape", 160, 100,
    [
        new("Appearance", new PropertyRow(new("native.shape", "Shape") { Default = "rectangle", Optional = true },
            new("native.radius", "Radius", PropertyRule.NotNegative) { Default = "0", Optional = true })),
        new("Fill", new PropertyRow(new("fillColor", Rule: PropertyRule.Color))),
        new("Stroke", new PropertyRow(new("native.strokeColor", Rule: PropertyRule.Color)),
            new PropertyRow(new("native.thickness", "Thickness", PropertyRule.NotNegative)) { Needs = "native.strokeColor" })
            { Needs = "native.thickness" }
    ])
    {
        Shortcut = 'R',
        Fill = (layer, _, _) =>
        {
            layer["fillColor"] = "#284266";
            layer["native"] = new JsonObject { ["shape"] = "rectangle", ["radius"] = 0, ["strokeColor"] = "#00000000", ["thickness"] = 0 };
        }
    };

    private static ControlKind Slider() => new("slider", 240, 40,
    [
        new("Appearance", new PropertyRow(new("orientation", "Orientation") { Default = "left-to-right" }) { Wide = true },
            new PropertyRow(new("min", "Min", PropertyRule.RangeStart) { Default = "0" }, new("max", "Max", PropertyRule.RangeEnd) { Default = "100" })),
        new("Fill", new PropertyRow(new("fillColor", "Level", PropertyRule.Color)),
            new PropertyRow(new("native.trackColor", "Track", PropertyRule.Color)), new PropertyRow(new("native.thumbColor", "Thumb", PropertyRule.Color))),
        new("Appearance", new PropertyRow(new("native.radius", "Radius", PropertyRule.NotNegative))) { Hidden = true }
    ])
    {
        Shortcut = 'S', SetsValue = true,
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

    // The font of a text, after the text itself where there is one for the whole control
    private static PropertySection TextSection(string align, params PropertyRow[] text) => new("Text",
    [
        .. text,
        new PropertyRow(new("font.family", "Font") { Default = "Arial" }) { Wide = true },
        new PropertyRow(new("font.size", "Size", PropertyRule.Positive) { Default = "14" }, new("font.bold", "Weight") { Default = "Regular", Words = ("Bold", "Regular") }),
        new PropertyRow(new(align, "Align")) { Wide = true }
    ]) { Needs = "font" };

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

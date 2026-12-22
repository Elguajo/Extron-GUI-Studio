using System.Globalization;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

// The right card's two tabs, built from the layer's record. Properties after Figma's Design panel: sections with a
// line between them, a title in sentence case, fields with their key inside, colours as a swatch and a hex.
// Code after Figma's Dev Mode: the values one copies with a click and the record itself, coloured.
public sealed record InspectorSection(string Title, IReadOnlyList<object> Rows);

// Keep the WPF containers when the selected layer changes. A presenter binds to the current row;
// changing its content reuses the template when the row type is the same.
internal sealed class InspectorSectionSlot : INotifyPropertyChanged
{
    public string Title { get; private set; } = "";
    public ObservableCollection<InspectorRowSlot> Rows { get; } = [];
    public event PropertyChangedEventHandler? PropertyChanged;

    public void Update(InspectorSection section)
    {
        if (Title != section.Title)
        {
            Title = section.Title;
            PropertyChanged?.Invoke(this, new(nameof(Title)));
        }
        for (int i = 0; i < section.Rows.Count; i++)
        {
            if (i == Rows.Count) Rows.Add(new(section.Rows[i]));
            else Rows[i].Value = section.Rows[i];
        }
        while (Rows.Count > section.Rows.Count) Rows.RemoveAt(Rows.Count - 1);
    }
}

internal sealed class InspectorRowSlot(object value) : INotifyPropertyChanged
{
    private object current = value;
    public object Value
    {
        get => current;
        set
        {
            if (ReferenceEquals(current, value)) return;
            current = value;
            PropertyChanged?.Invoke(this, new(nameof(Value)));
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}

// Two fields side by side, or one across the card when Right is null and Wide
public sealed record FieldPair(string LeftKey, string LeftValue, string? RightKey = null, string? RightValue = null, bool Wide = false,
    string? LeftProperty = null, string? RightProperty = null) : INotifyPropertyChanged
{
    public string LeftValue { get; private set; } = LeftValue;
    public string? RightValue { get; private set; } = RightValue;
    public event PropertyChangedEventHandler? PropertyChanged;

    // A row that changes is itself, not its values: WPF keeps the old object when the new one equals it, and the
    // field on screen would then miss every update sent to the new row.
    public bool Equals(FieldPair? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    public void UpdateValues(string left, string right)
    {
        if (LeftValue != left)
        {
            LeftValue = left;
            PropertyChanged?.Invoke(this, new(nameof(LeftValue)));
        }
        if (RightValue != right)
        {
            RightValue = right;
            PropertyChanged?.Invoke(this, new(nameof(RightValue)));
        }
    }

    public System.Windows.Visibility RightVisibility => RightKey is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public int LeftSpan => Wide ? 2 : 1;
    public System.Windows.Thickness LeftMargin => new(0, 0, Wide ? 0 : 4, 0);
}

// A colour as Figma shows a fill: the swatch, the hex without #, the opacity when it is not 100 %
public sealed record Swatch(string Hex, string Opacity, Brush Brush, string Tip, string? Property = null)
{
    public string EditValue => Opacity.Length == 0 ? Hex : ((SolidColorBrush)Brush).Color.ToString();
    public System.Windows.Visibility OpacityVisibility => Opacity.Length == 0 ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
}

// A row of colours: one (a fill) or two (a state's fill and its text); with a label on the left when there are several
public sealed record ColorRow(string? Label, Swatch First, Swatch? Second = null)
{
    public System.Windows.Visibility LabelVisibility => Label is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public System.Windows.Visibility SecondVisibility => Second is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public int FirstSpan => Second is null ? 2 : 1;
    public System.Windows.Thickness FirstMargin => new(0, 0, Second is null ? 0 : 3, 0);
}

// Dev Mode: a name and the value a click copies
public sealed record ValueRow(string Key, string Value, Brush? Swatch = null)
{
    public System.Windows.Visibility SwatchVisibility => Swatch is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
}

public enum CodeKind { Plain, Key, Text, Number, Literal }

// A behaviour row: what it says, and the layer a click selects (a link into this screen) or null (the button's own)
public sealed record BehaviorRow(string Text, string? Source = null, string? LinkKey = null);

public static class Inspector
{
    private static readonly string[] Roles = ["normal", "feedback", "pressed"];

    // Several layers: the frame around them, read-only, and the gaps between them. The first rows match a layer's, so a
    // drag updates them the same way. A dash: the gaps differ or the layers overlap on that axis.
    public static IReadOnlyList<InspectorSection> Group(PixelRect bounds, int? gapX, int? gapY) =>
    [
        new(Loc.T("PositionHead"), [new FieldPair("X", Num(bounds.X), "Y", Num(bounds.Y))]),
        new(Loc.T("LayoutHead"), [new FieldPair("W", Num(bounds.Width), "H", Num(bounds.Height))]),
        new(Loc.T("SpacingHead"), [new FieldPair(Loc.T("GapXKey"), GapText(gapX), Loc.T("GapYKey"), GapText(gapY),
            LeftProperty: InspectorModel.GapX, RightProperty: InspectorModel.GapY)]),
    ];

    public static string GapText(int? gap) => gap is { } pixels ? Num(pixels) : "—";

    public static IReadOnlyList<InspectorSection> Design(LayerView layer)
    {
        var data = layer.Data;
        var native = data["native"] as JsonObject;
        var sections = new List<InspectorSection>
        {
            new(Loc.T("PositionHead"), [new FieldPair("X", Num(layer.X), "Y", Num(layer.Y), LeftProperty: "X", RightProperty: "Y")]),
            new(Loc.T("LayoutHead"), [new FieldPair("W", Num(layer.Width), "H", Num(layer.Height), LeftProperty: "W", RightProperty: "H")]),
        };
        switch (layer.Kind)
        {
            case "shape":
            {
                var look = new List<object>();
                if (native?["shape"] is not null || native?["radius"] is not null)
                    look.Add(new FieldPair(Loc.T("ShapeKey"), Str(native?["shape"]) ?? "rectangle", Loc.T("RadiusKey"), Str(native?["radius"]) ?? "0", RightProperty: native?["radius"] is null ? null : "native.radius"));
                if (look.Count > 0) sections.Add(new(Loc.T("AppearanceHead"), look));
                if (Color(Str(data["fillColor"])) is { } fill) sections.Add(new(Loc.T("FillHead"), [new ColorRow(null, fill with { Property = "fillColor" })]));
                if (LayerView.Number(native?["thickness"]) > 0 && Color(Str(native?["strokeColor"])) is { } stroke)
                    sections.Add(new(Loc.T("StrokeHead"), [new ColorRow(null, stroke with { Property = "native.strokeColor" }), new FieldPair(Loc.T("ThicknessKey"), Str(native?["thickness"])!, LeftProperty: "native.thickness")]));
                break;
            }
            case "label":
                AddText(sections, data, Str(data["textAlign"]));
                if (Color(Str(data["textColor"])) is { } text) sections.Add(new(Loc.T("FillHead"), [new ColorRow(null, text with { Property = "textColor" })]));
                break;
            case "button":
            {
                if (native?["radius"] is not null)
                    sections.Add(new(Loc.T("AppearanceHead"), [new FieldPair(Loc.T("RadiusKey"), Str(native["radius"])!, LeftProperty: "native.radius")]));
                var rows = new List<object>();
                foreach (string role in Roles)
                {
                    var state = data["states"]?[role];
                    if (Color(Str(state?["fill"])) is not { } fill) continue;
                    string name = Str(state?["name"]) ?? role;
                    rows.Add(new ColorRow(name, fill with { Tip = Loc.Format("StateFillTip", name), Property = $"states.{role}.fill" },
                        Color(Str(state?["textColor"])) is { } ink ? ink with { Tip = Loc.Format("StateTextTip", name), Property = $"states.{role}.textColor" } : null));
                    if (Str(state?["text"]) is { } words) rows.Add(new FieldPair(name, words, Wide: true, LeftProperty: $"states.{role}.text"));
                }
                if (rows.Count > 0) sections.Add(new(Loc.T("StatesHead"), rows));
                AddText(sections, data, Str(data["states"]?["normal"]?["textAlign"]));
                break;
            }
            case "slider":
            {
                sections.Add(new(Loc.T("AppearanceHead"), [
                    new FieldPair(Loc.T("OrientationKey"), Str(data["orientation"]) ?? "left-to-right", Wide: true),
                    new FieldPair("Min", Str(data["min"]) ?? "0", "Max", Str(data["max"]) ?? "100", LeftProperty: "min", RightProperty: "max")]));
                var colors = new List<object>();
                if (Color(Str(data["fillColor"])) is { } level) colors.Add(new ColorRow(Loc.T("LevelKey"), level with { Property = "fillColor" }));
                if (Color(Str(native?["trackColor"])) is { } track) colors.Add(new ColorRow(Loc.T("TrackKey"), track with { Property = "native.trackColor" }));
                if (Color(Str(native?["thumbColor"])) is { } thumb) colors.Add(new ColorRow(Loc.T("ThumbKey"), thumb with { Property = "native.thumbColor" }));
                if (colors.Count > 0) sections.Add(new(Loc.T("FillHead"), colors));
                break;
            }
        }
        sections.Add(new(Loc.T("IdsHead"), [new FieldPair("Object", Str(data["objectId"]) ?? "—", "Control", Str(data["controlId"]) ?? "—", RightProperty: data["controlId"] is null ? null : "controlId")]));
        return sections;
    }

    // Nothing selected: the screen and the project, as Figma's right panel shows the page with nothing selected
    public static IReadOnlyList<InspectorSection> ScreenDesign(EditorSession session, ScreenView screen, string panel)
    {
        // An empty page is white, as a new page of GUI Designer
        var background = Color(screen.Background ?? "#FFFFFF")!;
        if (screen.Background is null) background = background with { Tip = Loc.T("DefaultBackgroundTip") };
        int pages = session.Screens.Count(s => s.Kind == ScreenKind.Page), popups = session.Screens.Count(s => s.Kind == ScreenKind.Popup);
        bool offline = session.Screens.Any(s => s.Kind == ScreenKind.Offline);
        string start = session.StartPage is { } key ? session.Screens.FirstOrDefault(s => s.Key == key)?.Name ?? key : session.Screens[0].Name;
        return
        [
            new(Loc.T("BackgroundHead"), [new ColorRow(null, background with { Property = "background" })]),
            new(Loc.T("PanelHead"), [
                new FieldPair(Loc.T("ModelKey"), panel, Wide: true),
                new FieldPair("W", Num(session.Size.Width), "H", Num(session.Size.Height))]),
            new(Loc.T("ProjectHead"), [
                new FieldPair(Loc.T("StartKey"), start, Wide: true),
                new FieldPair(Loc.T("PagesKey"), Num(pages), Loc.T("PopupsKey"), Num(popups)),
                new FieldPair("Offline Page", Loc.T(offline ? "On" : "Off"), Wide: true)]),
            new(Loc.T("IdsHead"), [new FieldPair("Object", Str(screen.Page["objectId"]) ?? "—", Wide: true)]),
        ];
    }

    public static IReadOnlyList<InspectorSection> ScreenCode(EditorSession session, ScreenView screen)
    {
        var sections = new List<InspectorSection>
        {
            new(Loc.T("IdsHead"), [new ValueRow("Object ID", Str(screen.Page["objectId"]) ?? "—"), new ValueRow("key", screen.Key)]),
        };
        var project = new List<object>();
        project.Add(new ValueRow("profile", session.Document.Profile));
        if (session.StartPage is { } start) project.Add(new ValueRow("startPage", start));
        if (project.Count > 0) sections.Add(new(Loc.T("ProjectHead"), project));
        if (Color(screen.Background) is { } background)
            sections.Add(new(Loc.T("ColorsHead"), [new ValueRow("background", screen.Background!.ToUpperInvariant(), background.Brush)]));
        return sections;
    }

    private static void AddText(List<InspectorSection> sections, JsonObject data, string? align)
    {
        if (data["font"] is not JsonObject font) return;
        bool bold = font["bold"]?.GetValue<bool>() == true;
        var rows = new List<object>
        {
            new FieldPair(Loc.T("FontKey"), Str(font["family"]) ?? "Arial", Wide: true),
            new FieldPair(Loc.T("SizeKey"), Str(font["size"]) ?? "14", Loc.T("WeightKey"), Loc.T(bold ? "Bold" : "Regular"), LeftProperty: "font.size"),
        };
        if (Str(data["text"]) is { } words) rows.Insert(0, new FieldPair(Loc.T("TextHead"), words, Wide: true, LeftProperty: "text"));
        if (align is not null) rows.Add(new FieldPair(Loc.T("AlignKey"), align, Wide: true));
        sections.Add(new(Loc.T("TextHead"), rows));
    }

    // Dev Mode's inspect: what a programmer copies — the IDs first, then where it is, then its colours
    public static IReadOnlyList<InspectorSection> Code(LayerView layer)
    {
        var data = layer.Data;
        var ids = new List<object> { new ValueRow("Object ID", Str(data["objectId"]) ?? "—") };
        if (Str(data["controlId"]) is { } control) ids.Add(new ValueRow("Control ID", control));
        ids.Add(new ValueRow("key", layer.Key));
        var sections = new List<InspectorSection>
        {
            new(Loc.T("IdsHead"), ids),
            new(Loc.T("LayoutHead"), [new ValueRow("rect", $"{layer.X}, {layer.Y}, {layer.Width}, {layer.Height}")]),
        };
        var colors = new List<object>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in Colors(data))
            if (seen.Add(value) && Color(value) is { } swatch)
                colors.Add(new ValueRow(name, value.ToUpperInvariant(), swatch.Brush));
        if (colors.Count > 0) sections.Add(new(Loc.T("ColorsHead"), colors));
        return sections;
    }

    private static IEnumerable<(string Name, string Value)> Colors(JsonObject data)
    {
        foreach (string field in new[] { "fillColor", "textColor" })
            if (Str(data[field]) is { } value) yield return (field, value);
        foreach (string role in Roles)
            foreach (string field in new[] { "fill", "textColor" })
                if (Str(data["states"]?[role]?[field]) is { } value) yield return ($"{role}.{field}", value);
        if (data["native"] is JsonObject native)
            foreach (var (name, node) in native)
                if (name.EndsWith("Color", StringComparison.Ordinal) && Str(node) is { } value) yield return (name, value);
    }

    // The record as the project keeps it; short arrays (rect) stay on one line
    public static IReadOnlyList<(string Text, CodeKind Kind)> Json(JsonNode? node)
    {
        var tokens = new List<(string, CodeKind)>();
        Write(node, 0);
        return tokens;

        void Write(JsonNode? value, int indent)
        {
            switch (value)
            {
                case null: tokens.Add(("null", CodeKind.Literal)); break;
                case JsonObject obj:
                {
                    if (obj.Count == 0) { tokens.Add(("{}", CodeKind.Plain)); break; }
                    tokens.Add(("{\n", CodeKind.Plain));
                    int i = 0;
                    foreach (var (name, child) in obj)
                    {
                        tokens.Add((new string(' ', indent + 2), CodeKind.Plain));
                        tokens.Add((Quote(name), CodeKind.Key));
                        tokens.Add((": ", CodeKind.Plain));
                        Write(child, indent + 2);
                        tokens.Add((++i < obj.Count ? ",\n" : "\n", CodeKind.Plain));
                    }
                    tokens.Add((new string(' ', indent) + "}", CodeKind.Plain));
                    break;
                }
                case JsonArray array when array.All(a => a is null or JsonValue):
                    tokens.Add(("[", CodeKind.Plain));
                    for (int i = 0; i < array.Count; i++)
                    {
                        if (i > 0) tokens.Add((", ", CodeKind.Plain));
                        Write(array[i], indent);
                    }
                    tokens.Add(("]", CodeKind.Plain));
                    break;
                case JsonArray array:
                    tokens.Add(("[\n", CodeKind.Plain));
                    for (int i = 0; i < array.Count; i++)
                    {
                        tokens.Add((new string(' ', indent + 2), CodeKind.Plain));
                        Write(array[i], indent + 2);
                        tokens.Add((i + 1 < array.Count ? ",\n" : "\n", CodeKind.Plain));
                    }
                    tokens.Add((new string(' ', indent) + "]", CodeKind.Plain));
                    break;
                case JsonValue leaf:
                    tokens.Add(leaf.GetValueKind() switch
                    {
                        JsonValueKind.String => (Quote(leaf.GetValue<string>()), CodeKind.Text),
                        JsonValueKind.Number => (leaf.ToJsonString(), CodeKind.Number),
                        _ => (leaf.ToJsonString(), CodeKind.Literal),
                    });
                    break;
            }
        }
    }

    public static string Text(IReadOnlyList<(string Text, CodeKind Kind)> tokens)
    {
        var text = new StringBuilder();
        foreach (var (part, _) in tokens) text.Append(part);
        return text.ToString();
    }

    private static readonly JsonSerializerOptions Relaxed = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private static string Quote(string value) => JsonSerializer.Serialize(value, Relaxed);

    // #RRGGBB or #AARRGGBB, as the canvas reads them
    public static Swatch? Color(string? value)
    {
        if (value is null) return null;
        try
        {
            var color = (System.Windows.Media.Color)ColorConverter.ConvertFromString(value);
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            int opacity = (int)Math.Round(color.A * 100 / 255.0);
            return new($"{color.R:X2}{color.G:X2}{color.B:X2}", opacity == 100 ? "" : $"{opacity}%", brush, value.ToUpperInvariant());
        }
        catch (Exception e) when (e is FormatException or NotSupportedException) { return null; }
    }

    private static string Num(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string? Str(JsonNode? node) => node switch
    {
        null => null,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>(),
        JsonValue v when v.GetValueKind() == JsonValueKind.Null => null,
        _ => node.ToJsonString(),
    };
}

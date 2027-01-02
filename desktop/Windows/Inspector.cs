using System.Globalization;
using System.ComponentModel;
using System.Collections.ObjectModel;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Media;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// The right card's two tabs, built from the layer's record. Properties after Figma's Design panel: sections with a
// line between them, a title in sentence case, fields with their key inside, colours as a swatch and a hex.
// Code after Figma's Dev Mode: the values one copies with a click and the record itself, coloured.
// Key is the section's name whatever the language: the user's order goes by it (Core/Panels/PanelSections.cs).
public sealed record InspectorSection(string Key, IReadOnlyList<object> Rows)
{
    public string Title { get; } = Loc.T(Key + "Head");
}

// Keep the WPF containers when the selected layer changes. A presenter binds to the current row;
// changing its content reuses the template when the row type is the same.
internal sealed class InspectorSectionSlot : INotifyPropertyChanged
{
    public string Title { get; private set; } = "";
    public ObservableCollection<InspectorRowSlot> Rows { get; } = [];
    public override string ToString() => Title;  // for a screen reader, as the slot's row below
    public event PropertyChangedEventHandler? PropertyChanged;

    public InspectorSection Update(InspectorSection section)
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
        return section with { Rows = Rows.Select(row => row.Value).ToArray() };
    }
}

internal sealed class InspectorRowSlot(object value) : INotifyPropertyChanged
{
    private object current = value;
    // The slot is reused, so what a screen reader says is asked of the row it holds now: the labels on its fields
    public override string ToString() => current switch
    {
        FieldPair field => field.RightKey is null ? field.LeftName : $"{field.LeftName}, {field.RightKey}",
        ColorRow color => color.Label ?? color.First.Tip,
        ValueRow line => line.Key,
        TurnRow => Loc.T("TurnKey"),
        _ => ""
    };
    public object Value
    {
        get => current;
        set
        {
            if (ReferenceEquals(current, value)) return;
            if (current is FieldPair pair && value is FieldPair next && pair.TakeValues(next)) return;
            if (current is ColorRow color && value is ColorRow nextColor && color.TakeValues(nextColor)) return;
            if (current is TurnRow turn && value is TurnRow nextTurn && turn.SameCommands(nextTurn))
            {
                turn.Refresh();
                return;
            }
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
    // What the left field is, said on hover and by a screen reader; its name when the section's title is its only label
    public string? LeftTip { get; init; }
    public string LeftName { get; init; } = LeftKey;

    public string LeftValue { get; private set; } = LeftValue;
    public string? RightValue { get; private set; } = RightValue;
    public event PropertyChangedEventHandler? PropertyChanged;

    // A row that changes is itself, not its values: WPF keeps the old object when the new one equals it, and the
    // field on screen would then miss every update sent to the new row.
    public bool Equals(FieldPair? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    internal bool TakeValues(FieldPair next)
    {
        if (LeftKey != next.LeftKey || RightKey != next.RightKey || Wide != next.Wide ||
            LeftProperty != next.LeftProperty || RightProperty != next.RightProperty ||
            LeftTip != next.LeftTip || LeftName != next.LeftName) return false;
        UpdateValues(next.LeftValue, next.RightValue);
        return true;
    }

    public void UpdateValues(string left, string? right)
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
public sealed record ColorRow(string? Label, Swatch First, Swatch? Second = null) : INotifyPropertyChanged
{
    // The button's state these colours are of: its name on the left shows it on the canvas (05-079)
    public string? State { get; } = ControlCatalog.RoleOf(First.Property);
    public string? StateTip => State is null ? null : $"{Label} · {Loc.T("State." + State)}";
    public System.Windows.Visibility StateVisibility => State is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;

    // The canvas shows this state now
    public bool Shown
    {
        get => shown;
        set
        {
            if (shown == value) return;
            shown = value;
            PropertyChanged?.Invoke(this, new(nameof(Shown)));
        }
    }
    private bool shown;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal bool TakeValues(ColorRow next)
    {
        if (Label != next.Label || State != next.State || !Same(First, next.First) || !Same(Second, next.Second)) return false;
        Shown = next.Shown;
        return true;

        static bool Same(Swatch? a, Swatch? b) =>
            a == b || (a is not null && b is not null && a.Hex == b.Hex && a.Opacity == b.Opacity &&
                a.Tip == b.Tip && a.Property == b.Property && a.Brush is SolidColorBrush first &&
                b.Brush is SolidColorBrush second && first.Color == second.Color && first.Opacity == second.Opacity);
    }

    // It changes, so it is itself, as a FieldPair is
    public bool Equals(ColorRow? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);

    public System.Windows.Visibility LabelVisibility => Label is null || State is not null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public System.Windows.Visibility SecondVisibility => Second is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    public int FirstSpan => Second is null ? 2 : 1;
    public System.Windows.Thickness FirstMargin => new(0, 0, Second is null ? 0 : 3, 0);
}

// Dev Mode: a name and the value a click copies
public sealed record ValueRow(string Key, string Value, Brush? Swatch = null, string? Tip = null)
{
    public System.Windows.Visibility SwatchVisibility => Swatch is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
}

public enum CodeKind { Plain, Key, Text, Number, Literal }

// A behaviour row: what it says, and the layer a click selects (a link into this screen) or null (the button's own)
public sealed record BehaviorRow(string Text, string? Source = null, string? LinkKey = null)
{
    public override string ToString() => Text;  // said by a screen reader instead of the record's dump
}

public static class Inspector
{
    private static readonly string[] Roles = ["normal", "feedback", "pressed"];

    // Several layers: the frame around them, read-only, and the gaps between them. The first rows match a layer's, so a
    // drag updates them the same way. A dash: the gaps differ or the layers overlap on that axis. Buttons have their
    // states here too (05-063).
    public static IReadOnlyList<InspectorSection> Group(PixelRect bounds, double? gapX, double? gapY, ControlBarModel shared, bool locked = false, TurnRow? turn = null) =>
    [
        new("Position", Place(new("X", Num(bounds.X), "Y", Num(bounds.Y)), turn)),
        new("Layout", [new FieldPair("W", Num(bounds.Width), "H", Num(bounds.Height))]),
        new("Spacing", [new FieldPair(Loc.T("GapXKey"), GapText(gapX), Loc.T("GapYKey"), GapText(gapY),
            LeftProperty: locked ? null : InspectorModel.GapX, RightProperty: locked ? null : InspectorModel.GapY)]),
        .. shared.Kind is { HasStates: true } kind ? [new InspectorSection("States", SharedStates(kind, shared))] : Array.Empty<InspectorSection>(),
    ];

    // X and Y, then the turns (05-126)
    private static IReadOnlyList<object> Place(FieldPair at, TurnRow? turn) => turn is null ? [at] : [at, turn];

    // The colours of each state as the selected buttons share them, a dash where they differ; one typed goes to all of
    // them. Each button keeps its own text, so there is no field for it.
    private static List<object> SharedStates(ControlKind kind, ControlBarModel shared)
    {
        return [.. kind.Card.Where(section => section.Title == "States").SelectMany(section => section.Rows)
            .Where(row => row.First.Rule == PropertyRule.Color && shared.Has(row.First.Path))
            .Select(row => new ColorRow(Name(row.First), Ink(row.First), row.Second is { } second && shared.Has(second.Path) ? Ink(second) : null))];

        string Name(PropertyField field) => (field.LabelFrom is { } from ? shared.Text(from) : null) ?? char.ToUpperInvariant(field.Label![0]) + field.Label[1..];
        Swatch Ink(PropertyField field) => (Color(shared.Text(field.Path)) ?? new Swatch("—", "", Brushes.Transparent, "")) with
            { Tip = Loc.Format(field.Tip + "Tip", Name(field)), Property = field.Path };
    }

    public static string GapText(double? gap) => gap is { } pixels ? Num(pixels) : "—";

    // The number a program works with; the internal one is a section the user may add (05-079)
    // Where the layer is, then what ControlCatalog says of its kind, then its IDs
    public static IReadOnlyList<InspectorSection> Design(LayerView layer, TurnRow? turn = null)
    {
        var data = layer.Data;
        string? Free(string field) => layer.Locked ? null : field;  // a locked layer's place and size are only read
        return
        [
            new("Position", Place(new("X", Num(layer.X), "Y", Num(layer.Y), LeftProperty: Free("X"), RightProperty: Free("Y")), turn)),
            new("Layout", [new FieldPair("W", Num(layer.Width), "H", Num(layer.Height), LeftProperty: Free("W"), RightProperty: Free("H"))]),
            .. Sections(ControlCatalog.Find(layer.Kind)?.Card ?? [], data),
            .. Numbers(data)
        ];
    }

    // The numbers this program gives (ProjectSetup): the one a program works with, then the internal ones, a section the
    // user may add (05-079)
    private static IEnumerable<InspectorSection> Numbers(JsonObject data)
    {
        foreach (var rule in ProjectSetup.Current.Numbers.OrderByDescending(rule => rule.Editable))
            if (Str(At(data, rule.Path)) is { } number)
                yield return rule.Editable ? new(PanelSections.Ids, [new FieldPair(rule.Label, number, Wide: true, LeftProperty: rule.Path) { LeftTip = NumberTip(rule) }])
                    : new(PanelSections.ObjectId, [new FieldPair("", number, Wide: true) { LeftName = rule.Label, LeftTip = NumberTip(rule) }]);
    }

    private static IEnumerable<ValueRow> NumberRows(JsonObject data) => ProjectSetup.Current.Numbers.OrderByDescending(rule => rule.Editable)
        .Select(rule => (Rule: rule, Number: Str(At(data, rule.Path)))).Where(one => one.Number is not null).Select(one => new ValueRow(one.Rule.Label, one.Number!, Tip: NumberTip(one.Rule)));

    private static string? NumberTip(NumberRule rule) => Loc.Complete(rule.Name + "Tip") ? Loc.T(rule.Name + "Tip") : null;

    // A described card (05-028) filled from a layer's record. A section without rows is left out.
    public static IEnumerable<InspectorSection> Sections(IReadOnlyList<PropertySection> card, JsonObject data)
    {
        foreach (var section in card)
        {
            if (section.Hidden || !Has(data, section.Needs)) continue;
            var rows = section.Rows.Where(row => Has(data, row.Needs)).Select(row => Row(row, data)).OfType<object>().ToList();
            if (rows.Count > 0) yield return new(section.Title, rows);
        }
    }

    private static object? Row(PropertyRow row, JsonObject data)
    {
        var (first, second) = (row.First, row.Second);
        if (first.Rule == PropertyRule.Color)
            return Ink(first, data) is { } ink ? new ColorRow(Label(first, data), ink, second is null ? null : Ink(second, data)) : null;
        if (!Stands(first, data) && (second is null || !Stands(second, data))) return null;
        return new FieldPair(Label(first, data) ?? "", Value(first, data), second is null ? null : Label(second, data) ?? "",
            second is null ? null : Value(second, data), row.Wide, Edits(first, data), second is null ? null : Edits(second, data));
    }

    private static Swatch? Ink(PropertyField field, JsonObject data) => Color(Str(At(data, field.Path))) is not { } swatch ? null
        : (field.Tip is null ? swatch : swatch with { Tip = Loc.Format(field.Tip + "Tip", Label(field, data) ?? "") }) with { Property = field.Path };

    private static string? Label(PropertyField field, JsonObject data) =>
        field.LabelFrom is { } from ? Str(At(data, from)) ?? field.Label : field.Label is null ? null : Loc.T(field.Label + "Key");

    private static string Value(PropertyField field, JsonObject data)
    {
        var node = At(data, field.Path);
        if (field.Words is { } words) return Loc.T(node is JsonValue value && value.TryGetValue(out bool on) && on ? words.True : words.False);
        return Str(node) ?? field.Default ?? "";
    }

    // Worth a row: the layer has it, or its usual value is always shown
    private static bool Stands(PropertyField field, JsonObject data) => At(data, field.Path) is not null || (field.Default is not null && !field.Optional);

    private static string? Edits(PropertyField field, JsonObject data) =>
        field.Rule is null || (field.Optional && At(data, field.Path) is null) ? null : field.Path;

    private static bool Has(JsonObject data, string? path) => path is null || At(data, path) switch
    {
        null => false,
        JsonObject => true,
        var node => LayerView.Number(node) is { } number ? number > 0 : Color(Str(node)) is not null
    };

    public static JsonNode? At(JsonObject data, string path)
    {
        JsonNode? node = data;
        foreach (string part in path.Split('.')) node = (node as JsonObject)?[part];
        return node;
    }

    // Nothing selected: the screen and the project, as Figma's right panel shows the page with nothing selected
    public static IReadOnlyList<InspectorSection> ScreenDesign(EditorSession session, ScreenView screen, string panel)
    {
        bool own = session.Document.Preset is null;  // a canvas drawn, not a touch panel's
        // An empty page is white, as a new page of GUI Designer
        var background = Color(screen.Background ?? "#FFFFFF")!;
        if (screen.Background is null) background = background with { Tip = Loc.T("DefaultBackgroundTip") };
        int pages = session.Screens.Count(s => s.Kind == ScreenKind.Page), popups = session.Screens.Count(s => s.Kind == ScreenKind.Popup);
        bool special = session.Screens.Any(s => s.Kind == ScreenKind.Special);
        string start = session.StartPage is { } key ? session.Screens.FirstOrDefault(s => s.Key == key)?.Name ?? key : session.Screens[0].Name;
        return
        [
            new("Background", [new ColorRow(null, background with { Property = "background" })]),
            new("Panel", [
                new FieldPair(Loc.T("ModelKey"), panel, Wide: true),
                own ? new FieldPair("W", Num(session.Size.Width), "H", Num(session.Size.Height), LeftProperty: EditorSession.CanvasWidth, RightProperty: EditorSession.CanvasHeight)
                    : new FieldPair("W", Num(session.Size.Width), "H", Num(session.Size.Height))]),
            new("Project", [
                new FieldPair(Loc.T("StartKey"), start, Wide: true),
                new FieldPair(Loc.T("PagesKey"), Num(pages), Loc.T("PopupsKey"), Num(popups)),
                .. session.Document.SpecialName is { } name ? [new FieldPair(name, Loc.T(special ? "On" : "Off"), Wide: true)] : Array.Empty<FieldPair>()]),
            .. Numbers(screen.Page)
        ];
    }

    public static IReadOnlyList<InspectorSection> ScreenCode(EditorSession session, ScreenView screen)
    {
        var sections = new List<InspectorSection>
        {
            new("Ids", [.. NumberRows(screen.Page), new ValueRow("key", screen.Key)]),
        };
        var project = new List<object>();
        project.Add(session.Document.Preset is { } preset ? new ValueRow("profile", preset) : new ValueRow("canvas", $"{session.Size.Width} × {session.Size.Height}"));
        if (session.StartPage is { } start) project.Add(new ValueRow("startPage", start));
        if (project.Count > 0) sections.Add(new("Project", project));
        if (Color(screen.Background) is { } background)
            sections.Add(new("Colors", [new ValueRow("background", screen.Background!.ToUpperInvariant(), background.Brush)]));
        return sections;
    }

    // Dev Mode's inspect: what a programmer copies — the IDs first, then where it is, then its colours
    public static IReadOnlyList<InspectorSection> Code(LayerView layer)
    {
        var data = layer.Data;
        var ids = new List<object>();
        ids.AddRange(NumberRows(data));
        ids.Add(new ValueRow("key", layer.Key));
        var sections = new List<InspectorSection>
        {
            new("Ids", ids),
            new("Layout", [new ValueRow("rect", $"{layer.X}, {layer.Y}, {layer.Width}, {layer.Height}")]),
        };
        var colors = new List<object>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in Colors(data))
            if (seen.Add(value) && Color(value) is { } swatch)
                colors.Add(new ValueRow(name, value.ToUpperInvariant(), swatch.Brush));
        if (colors.Count > 0) sections.Add(new("Colors", colors));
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

    private static string Num(double value) => Pixels.Text(value);

    private static string? Str(JsonNode? node) => node switch
    {
        null => null,
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>(),
        JsonValue v when v.GetValueKind() == JsonValueKind.Null => null,
        _ => node.ToJsonString(),
    };
}

using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace Editor.Windows;

// Where a tooltip stands by its element; the other side when the screen has no room
public enum TipSide { Below, Above, Right }

// What a tooltip says, in parts (05-123): the name, its keys beside it and a note under them, as Figma's and Illustrator's.
// The element's ToolTip stays one plain text, for a screen reader reads that. The style in Controls.xaml shows the parts.
// They are given and not read out of the text: a layer may be called "Button (B)".
// Teaches: the note says how a tool works. It is seen only when Settings ask for it; why a tool is dimmed is always seen.
public sealed record Tip(string Name, string Keys = "", string Note = "", bool Teaches = false)
{
    static Tip()
    {
        // As Figma's: soon, and from one tool to the next at once
        ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(500));
        ToolTipService.BetweenShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(300));
    }

    public static readonly DependencyProperty PartsProperty = DependencyProperty.RegisterAttached("Parts", typeof(Tip), typeof(Tip));
    public static Tip? GetParts(DependencyObject element) => (Tip?)element.GetValue(PartsProperty);
    public static void SetParts(DependencyObject element, Tip? value) => element.SetValue(PartsProperty, value);

    // Set on a bar, it holds for everything in it
    public static readonly DependencyProperty SideProperty = DependencyProperty.RegisterAttached("Side", typeof(TipSide), typeof(Tip),
        new FrameworkPropertyMetadata(TipSide.Below, FrameworkPropertyMetadataOptions.Inherits));
    public static TipSide GetSide(DependencyObject element) => (TipSide)element.GetValue(SideProperty);
    public static void SetSide(DependencyObject element, TipSide value) => element.SetValue(SideProperty, value);

    // In XAML: the keys at the end of a text that does not change, "Close (Esc)". Not called Keys: a binding to the record's Keys would find this property instead
    public static readonly DependencyProperty EndKeysProperty = DependencyProperty.RegisterAttached("EndKeys", typeof(string), typeof(Tip), new PropertyMetadata(""));
    public static string GetEndKeys(DependencyObject element) => (string)element.GetValue(EndKeysProperty);
    public static void SetEndKeys(DependencyObject element, string value) => element.SetValue(EndKeysProperty, value);

    private string Text { get; init; } = Name;

    // "Undo (Ctrl+Z)"; rest goes on after it with its own sign: " · select a layer"
    public static void Set(FrameworkElement element, string name, string keys = "", string rest = "", bool teaches = false)
    {
        string text = name + (keys == "" ? "" : $" ({keys})") + rest;
        SetParts(element, new(name, keys, NoteOf(rest), teaches) { Text = text });
        element.ToolTip = text;
    }

    public static void Set(FrameworkElement element, Command command) => Set(element, command.Text, command.Keys);

    // What a tool is called and how it works, with a place for the keys: "Hand{0} — drag to move the view"
    public static void SetPattern(FrameworkElement element, string pattern, string keys)
    {
        int at = pattern.IndexOf("{0}", StringComparison.Ordinal);
        Set(element, pattern[..at], keys, pattern[(at + 3)..], teaches: true);
    }

    // The note stands on a line of its own: without its sign, as a sentence. After a line break it is there already, and a
    // file's or a project's name stays as it is written.
    private static string NoteOf(string rest)
    {
        string note = rest.TrimStart(' ', '·', '—');
        return note == "" ? "" : note[0] == '\n' ? note[1..] : char.ToUpper(note[0], CultureInfo.CurrentCulture) + note[1..];
    }

    // Of an element whose ToolTip was set past Set since, only that text is true
    public static Tip Of(string text, DependencyObject? element)
    {
        if (element is null) return new(text);
        if (GetParts(element) is { } parts && parts.Text == text) return parts;
        string keys = GetEndKeys(element), hint = $" ({keys})";
        return keys != "" && text.EndsWith(hint, StringComparison.Ordinal) ? new(text[..^hint.Length], keys) : new(text);
    }

    // What is seen of it
    public Tip Shown => Teaches && !AppSettings.Current.ToolNotes ? this with { Note = "" } : this;

    // The style's: what the tooltip shows and the element it belongs to
    public static IMultiValueConverter Read { get; } = new Reader();

    private sealed class Reader : IMultiValueConverter
    {
        public object? Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values[0] is string text ? Of(text, values[1] as DependencyObject).Shown : null;
        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
    }

    // The style's: the tooltip stands in the middle of its element's side, not at the mouse
    public static readonly DependencyProperty PlacedProperty = DependencyProperty.RegisterAttached("Placed", typeof(bool), typeof(Tip), new PropertyMetadata(false, (at, _) =>
    {
        var tip = (ToolTip)at;
        // The side is read as it opens: a trigger of the style would come after the tooltip has its place
        tip.CustomPopupPlacementCallback = (size, element, _) => Places(tip.PlacementTarget is { } target ? GetSide(target) : TipSide.Below, size, element);
    }));
    public static bool GetPlaced(DependencyObject tip) => (bool)tip.GetValue(PlacedProperty);
    public static void SetPlaced(DependencyObject tip, bool value) => tip.SetValue(PlacedProperty, value);

    // The first that fits. The gap is the style's margin: here all is in pixels of the monitor.
    private static CustomPopupPlacement[] Places(TipSide side, Size tip, Size element)
    {
        double x = (element.Width - tip.Width) / 2, y = (element.Height - tip.Height) / 2;
        CustomPopupPlacement below = new(new(x, element.Height), PopupPrimaryAxis.Horizontal), above = new(new(x, -tip.Height), PopupPrimaryAxis.Horizontal);
        return side switch
        {
            TipSide.Above => [above, below],
            TipSide.Right => [new(new(element.Width, y), PopupPrimaryAxis.Vertical), new(new(-tip.Width, y), PopupPrimaryAxis.Vertical)],
            _ => [below, above]
        };
    }
}

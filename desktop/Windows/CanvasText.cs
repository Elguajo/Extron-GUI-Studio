using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Canvas;
using Editor.Core.Editing;

namespace Editor.Windows;

// The words of a control typed on the canvas, in their own place, font and colour (05-118), after Figma. A field of the
// system stands over the canvas: the caret, the selection by a double or a triple click, the clipboard and the undo of the
// typing are its own. Esc, Enter and a click elsewhere keep what is typed: the document gets it once, as one step of undo.
public sealed class CanvasText(System.Windows.Controls.Canvas layer, Func<EditorSession> current, Func<Camera> camera, Action leave)
{
    // The text of a WPF field begins this far from its side
    private const double Inset = 2;
    // Beside the longest text, for the caret: without it the field would scroll
    private const double Spare = 8;

    private sealed record Open(TextBox Box, EditorSession Session, string Key);
    private Open? open;

    public bool Typing => open is not null;
    public TextBox? Box => open?.Box;  // for the tests

    // at: the caret goes there, in units of the canvas; null: all the words are selected, so that typing replaces them
    public void Begin(string key, Point? at)
    {
        Finish();
        var session = current();
        if (!session.HasText(key)) return;
        session.BeginText(key);
        // A new field for each text: its undo holds nothing of another one
        var box = new TextBox { Style = Look, Text = session.TextOf(key), ContextMenu = null };
        AutomationProperties.SetName(box, session.Layer(key)!.Name);
        open = new(box, session, key);
        layer.Children.Add(box);
        box.TextChanged += (_, _) => Place();
        box.PreviewKeyDown += (_, e) => { if (Key(e.Key)) e.Handled = true; };
        box.LostKeyboardFocus += LostFocus;
        Place();
        box.UpdateLayout();
        if (at is { } point) box.CaretIndex = IndexAt(box, layer.TranslatePoint(point, box)); else box.SelectAll();
        box.Focus();
    }

    // Keeps what is typed
    public void Finish() => End(keep: true);

    // The canvas was drawn from another document, selection or mode: the field follows its layer or goes with it
    public void Follow()
    {
        if (open is not { } typed) return;
        if (typed.Session == current() && typed.Session.TextEdited == typed.Key) Place();
        else End(keep: false);
    }

    private void End(bool keep)
    {
        if (open is not { } typed) return;
        open = null;  // first: what is written refreshes the window
        typed.Box.LostKeyboardFocus -= LostFocus;
        bool held = typed.Box.IsKeyboardFocusWithin;
        layer.Children.Remove(typed.Box);
        typed.Session.EndText(keep ? typed.Box.Text : null);
        if (held) leave();
    }

    // The drawn text is one line, so Enter has no new one to make. False: the key is the text's own. Public for the tests,
    // whose window has no keyboard.
    public bool Key(Key key)
    {
        if (!Typing || key is not (System.Windows.Input.Key.Enter or System.Windows.Input.Key.Escape)) return false;
        Finish();
        return true;
    }

    private void LostFocus(object sender, KeyboardFocusChangedEventArgs e) => Finish();

    // Over the layer, and wider or higher where its words stand out of it, so that a click on any of them finds the field
    public void Place()
    {
        if (open is not { } typed || typed.Session.Layer(typed.Key) is not { } drawn || LayerPainters.PlaceOf(typed.Session, drawn) is not { } words) return;
        var (view, box) = (camera(), typed.Box);
        var page = SceneLayout.Place(typed.Session).First(placed => placed.Screen.Key == typed.Session.ActiveScreen);
        var corner = view.ToView(page.X + drawn.X, page.Y + drawn.Y);
        double scale = view.Scale, width = drawn.Width * scale, height = drawn.Height * scale;

        box.FontFamily = new(words.Family);
        box.FontWeight = words.Bold ? FontWeights.Bold : FontWeights.Normal;
        box.FontSize = Math.Max(.1, words.Size * scale);
        var color = Color.FromArgb(words.Color.Alpha, words.Color.Red, words.Color.Green, words.Color.Blue);
        box.Foreground = new SolidColorBrush(color);
        box.CaretBrush = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));

        double text = words.Width(box.Text) * scale, pad = TextPlace.Pad * scale;
        double side = Math.Max(0, pad - Inset);
        // A side that stands closer than the field's own inset is moved out by the rest
        double left = corner.X, wide;
        (box.TextAlignment, wide) = words.Align switch
        {
            "center" => (TextAlignment.Center, Math.Max(width, text + 2 * Spare)),
            "right" => (TextAlignment.Right, Math.Max(width, text + pad + Spare)),
            _ => (TextAlignment.Left, Math.Max(width, text + pad + Spare))
        };
        if (words.Align == "center") left += (width - wide) / 2;
        else if (words.Align == "right") left += width - wide + side + Inset - pad;
        else left += pad - Inset - side;

        double top = words.Baseline * scale - box.FontFamily.Baseline * box.FontSize, line = box.FontFamily.LineSpacing * box.FontSize;
        double above = Math.Min(0, top);
        box.Padding = new(words.Align == "left" ? side : 0, top - above, words.Align == "right" ? side : 0, 0);
        box.Width = wide;
        box.Height = Math.Max(height, top + line) - above;
        System.Windows.Controls.Canvas.SetLeft(box, left);
        System.Windows.Controls.Canvas.SetTop(box, corner.Y + above);
    }

    // Between the two letters nearest to the point
    private static int IndexAt(TextBox box, Point at)
    {
        int index = box.GetCharacterIndexFromPoint(at, snapToText: true);
        if (index < 0) return box.Text.Length;
        if (index >= box.Text.Length) return index;
        double before = box.GetRectFromCharacterIndex(index).X, after = box.GetRectFromCharacterIndex(index, trailingEdge: true).X;
        return Math.Abs(at.X - after) < Math.Abs(at.X - before) ? index + 1 : index;
    }

    // The field gives its Padding to the host by itself. Bare: no frame, no background, no pairs of letters drawn closer, as the canvas draws none
    private static readonly Style Look = MakeLook();

    private static Style MakeLook()
    {
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        host.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        host.SetValue(UIElement.FocusableProperty, false);
        var ground = new FrameworkElementFactory(typeof(Border));
        ground.SetValue(Border.BackgroundProperty, Brushes.Transparent);  // a click beside the words belongs to the field too
        ground.AppendChild(host);
        var style = new Style(typeof(TextBox));
        foreach (var (property, value) in new (DependencyProperty, object?)[]
        {
            (FrameworkElement.OverridesDefaultStyleProperty, true), (Control.TemplateProperty, new ControlTemplate(typeof(TextBox)) { VisualTree = ground }),
            (FrameworkElement.FocusVisualStyleProperty, null), (FrameworkElement.CursorProperty, Cursors.IBeam), (TextBox.TextWrappingProperty, TextWrapping.NoWrap),
            (System.Windows.Documents.Typography.KerningProperty, false), (System.Windows.Documents.Typography.StandardLigaturesProperty, false),
            (TextOptions.TextFormattingModeProperty, TextFormattingMode.Ideal), (FrameworkElement.FlowDirectionProperty, FlowDirection.LeftToRight)
        }) style.Setters.Add(new Setter(property, value));
        style.Seal();
        return style;
    }
}

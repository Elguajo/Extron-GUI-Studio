using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-104: X, Y, W and H pulled by the name of the field
internal static partial class Program
{
    static void CheckFieldDragTool()
    {
        foreach (double zoom in new[] { .5, 2 })
        {
            var (s, keys) = SmartRow([new(40, 600, 240, 50)]);
            string untouched = s.Document.Serialize();
            var camera = new Camera(zoom, 30, 20);
            void To(ICanvasTool tool, double x, bool shift = false) => tool.Update(camera, x, 0, shift, false);
            using (var pull = FieldDragTool.Start(s, "W", 500)!)
            {
                To(pull, 501);
                Check(pull.Preview is null, "a pulled field: a hand that shakes changes nothing");
                To(pull, 520);
                Check(pull.Preview!.Rect.Width == 260 && s.Document.Serialize() == untouched, $"a pulled field, zoom {zoom}: 20 to the right are 20 px, only shown");
                To(pull, 505);
                pull.Commit();
                Check(s.RectOf(keys[0]).Width == 245 && s.Undo() && s.Document.Serialize() == untouched && !s.CanUndo, $"a pulled field, zoom {zoom}: back to +5 is 245, one step of undo");
            }
            using (var pull = FieldDragTool.Start(s, "W", 500)!)
            {
                To(pull, 523, shift: true);
                Check(pull.Preview!.Rect.Width == 260, "a pulled field: Shift goes by 10");
                ((ICanvasTool)pull).ModifiersChanged(camera, false, false);
                Check(pull.Preview!.Rect.Width == 263, "a pulled field: Shift let go, by 1 again");
                To(pull, -9000);
                Check(pull.Preview!.Rect.Width == 1, "a pulled field: no narrower than a pixel");
                To(pull, 500);
                pull.Commit();
                Check(!s.CanUndo, "a pulled field: back at the start nothing is written");
            }
            using (var pull = FieldDragTool.Start(s, "X", 500)!)
            {
                To(pull, 440);
                pull.Commit();
                Check(s.RectOf(keys[0]).X == -20 && s.Undo(), "a pulled field: X goes past the edge, as typed");
            }
            var late = FieldDragTool.Start(s, "Y", 500)!;
            To(late, 540);
            s.EditProperty(keys[0], "name", "Other");
            Check(!late.IsCurrent, "a pulled field: another edit ends it");
            late.Commit();
            Check(s.RectOf(keys[0]).Y == 600, "a pulled field: let go late, it writes nothing");
        }

        var (many, two) = SmartRow([new(40, 600, 240, 50), new(400, 600, 100, 50)]);
        using (var pull = FieldDragTool.Start(many, "W", 0)!)
        {
            pull.Update(new(1, 0, 0), 30, 0, false, false);
            pull.Commit();
        }
        Check(many.RectOf(two[0]).Width == 270 && many.RectOf(two[1]).Width == 130 && many.Undo() && !many.CanUndo, "a pulled field: several layers grow each from its own width, one step of undo");
        many.Lock(two, true);
        Check(FieldDragTool.Start(many, "W", 0) is null && FieldDragTool.Start(many, "controlId", 0) is null, "a pulled field: not of a locked layer, nor an ID");
    }

    static void CheckFieldDragWindow()
    {
        // Off the Control Panel at first: the right card has these fields
        AppSettings.Current.ControlBar["Design"] = ["geometry"];
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 1600, Height = 860 };
        window.Show();
        try
        {
            var w = window.Session;
            w.Select("mute");
            window.UpdateLayout();
            var before = w.RectOf("mute");
            static IEnumerable<TextBox> Boxes(DependencyObject at) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at)).Select(i => VisualTreeHelper.GetChild(at, i))
                .SelectMany(child => child is TextBox box ? [box] : Boxes(child));
            TextBox InCard(string field) => Boxes(window.InspectorPanel).First(box => Equals(box.Tag, field) && box.IsVisible);
            TextBox InBar(string field) => Boxes(window.ControlPanel.BarContent("geometry")).First(box => Equals(box.Tag, field));
            Border Frame(TextBox box) => (Border)((FrameworkElement)box.Parent).Parent;
            string? Drags(TextBox box) => FieldEditor.GetDrags(Frame(box));
            Check(new[] { "X", "Y", "W", "H" }.All(field => Drags(InCard(field)) == field && Drags(InBar(field)) == field), "a pulled field: both panels offer X, Y, W and H");

            window.PullField("W", InCard("W"), new(500, 0));
            Check(Mouse.OverrideCursor == Cursors.SizeWE, "a pulled field: the arrow to both sides stays over the whole window");
            window.DragTo(new(520, 40), ModifierKeys.None);
            string wide = $"{before.Width + 20}";
            Check(InCard("W").Text == wide && InBar("W").Text == wide && w.RectOf("mute") == before, "a pulled field: both panels follow, the project waits");
            window.EditKey(Key.Escape, ModifierKeys.None);
            window.Release();
            Check(!window.Gesture && InCard("W").Text == $"{before.Width}" && InBar("W").Text == $"{before.Width}" && !w.CanUndo && Mouse.OverrideCursor is null, "a pulled field: Esc brings the number back, a late release does nothing");

            window.PullField("H", InBar("H"), new(500, 0));
            window.DragTo(new(512, 0), ModifierKeys.None);
            window.Release();
            Check(w.RectOf("mute").Height == before.Height + 12 && InCard("H").Text == $"{before.Height + 12}" && window.EditKey(Key.Z, ModifierKeys.Control) &&
                w.RectOf("mute") == before && !w.CanUndo && InCard("H").Text == $"{before.Height}", "a pulled field: from the Control Panel too, Ctrl+Z brings both back");

            window.PullField("X", InCard("X"), new(500, 0));
            w.Select("volume");
            Check(!window.Gesture && Mouse.OverrideCursor is null, "a pulled field: another selection ends it");
            w.Select("mute");
            w.Lock(["mute"], true);
            window.UpdateLayout();
            Check(Boxes(window.ControlPanel.BarContent("geometry")).All(box => FieldEditor.GetDrags(Frame(box)) is null), "a pulled field: a locked layer's fields cannot be pulled");
            w.Undo();
        }
        finally
        {
            window.Close();
            AppSettings.Current.ControlBar.Clear();
        }
    }
}

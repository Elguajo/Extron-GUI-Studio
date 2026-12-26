using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-010: alignment keys in the window, Figma's Alt+A, H, D, W, V, S. The operation itself is checked in
// CoreTests/AlignTests.cs; here the keys reach it, refresh the card and stay out of Logic and text fields.
internal static partial class Program
{
    static void CheckAlignKeys()
    {
        var window = new EditorWindow();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        var (mute, volume) = (w.RectOf("mute"), w.RectOf("volume"));
        var frame = LayerGeometry.Bounds([mute, volume])!.Value;
        w.SelectMany(["mute", "volume"]);
        foreach (var (key, align) in new[] { (Key.A, LayerAlign.Left), (Key.H, LayerAlign.HorizontalCenter), (Key.D, LayerAlign.Right),
            (Key.W, LayerAlign.Top), (Key.V, LayerAlign.VerticalCenter), (Key.S, LayerAlign.Bottom) })
        {
            var selection = window.CommandOf("Align" + align);
            var screen = window.CommandOf("Screen" + align);
            Check(selection.Has(key, ModifierKeys.Alt) && screen.Shortcuts.Count == 0 && selection.Run(),
                $"alignment menu: only selection owns Alt+{key}");
            string fromMenu = w.Document.Serialize();
            Check(w.Undo() && !w.CanUndo && w.Document.Serialize() == untouched, $"menu: undo {align} once");

            var target = LayerGeometry.Align(frame, new(0, 0, w.Size.Width, w.Size.Height), align);
            Check(screen.Run() && w.SelectionBounds == target &&
                w.RectOf("volume").X - w.RectOf("mute").X == volume.X - mute.X &&
                w.RectOf("volume").Y - w.RectOf("mute").Y == volume.Y - mute.Y &&
                w.Undo() && !w.CanUndo && w.Document.Serialize() == untouched, $"screen menu: {align} keeps the group intact");

            bool handled = window.EditKey(key, ModifierKeys.Alt);
            Check(w.Document.Serialize() == fromMenu, $"Alt+{key} matches the menu");
            Check(handled && w.RectOf("mute") == LayerGeometry.Align(mute, frame, align) && w.RectOf("volume") == LayerGeometry.Align(volume, frame, align) &&
                w.Selected.Count == 2, $"Alt+{key}: {align} for the selected group");
            var bounds = w.SelectionBounds!.Value;
            Check(((FieldPair)window.InspectorPanel.Sections[0].Rows[0]).LeftValue == bounds.X.ToString() &&
                ((FieldPair)window.InspectorPanel.Sections[0].Rows[0]).RightValue == bounds.Y.ToString(), $"Alt+{key}: the card shows the new common frame");
            window.EditKey(Key.Z, ModifierKeys.Control);
            Check(w.Document.Serialize() == untouched && w.Selected.Count == 2, $"Alt+{key}: Ctrl+Z returns the group");
        }
        Check(!window.EditKey(Key.Q, ModifierKeys.Alt) && !w.CanUndo, "another Alt key is not an alignment");

        // Equal gaps: Ctrl+Alt+H and V from three layers on; the card shows a gap once it is the same everywhere
        var gaps = ModifierKeys.Control | ModifierKeys.Alt;
        FieldPair Gaps() => (FieldPair)window.InspectorPanel.Sections[2].Rows[0];
        Check(Gaps() is { LeftValue: "46", RightValue: "—" } && !window.EditKey(Key.H, gaps) && !w.CanUndo, "two layers: the card shows their gap, Ctrl+Alt+H has nothing to share out");
        w.SelectMany(["title", "mute", "volume"]);
        Check(Gaps() is { LeftValue: "—", RightValue: "—" } && window.EditKey(Key.V, gaps) && w.RectOf("mute").Y == 171 && w.RectOf("volume").Y == 244 &&
            Gaps() is { LeftValue: "—", RightValue: "7" } && w.Selected.Count == 3, "Ctrl+Alt+V: equal vertical gaps, and the card shows them");
        window.EditKey(Key.W, ModifierKeys.Alt);
        Check(Gaps().RightValue == "—", "aligning the same layers updates the gap on the card");
        window.EditKey(Key.Z, ModifierKeys.Control);
        window.EditKey(Key.Z, ModifierKeys.Control);
        Check(w.Document.Serialize() == untouched && !w.CanUndo, "Ctrl+Z returns the three layers");
        window.EditKey(Key.H, gaps);
        Check(w.CanUndo && w.RectOf("title") == new PixelRect(112, 108, 390, 56) && w.Undo() && !w.CanUndo, "Ctrl+Alt+H: one undo step on the other axis");
        w.SetMode(EditorMode.Logic);
        Check(!window.EditKey(Key.V, gaps) && !w.CanUndo, "Logic: Ctrl+Alt+V does nothing");
        w.SetMode(EditorMode.Design);

        w.Select("mute");
        window.EditKey(Key.D, ModifierKeys.Alt);
        Check(w.RectOf("mute") == mute with { X = w.Size.Width - mute.Width } && w.Undo(), "Alt+D on one layer: to the right edge of the screen");
        w.SetMode(EditorMode.Logic);
        Check(!window.CommandOf("ScreenLeft").Run() && !window.CommandOf("AlignLeft").Run() && !w.CanUndo,
            "both alignment menus recheck the mode when invoked");
        Check(!window.EditKey(Key.A, ModifierKeys.Alt) && !w.CanUndo, "Logic: Alt+A does nothing");
        w.SetMode(EditorMode.Design);
        w.Select(null);
        Check(!window.EditKey(Key.A, ModifierKeys.Alt) && !w.CanUndo, "nothing selected: Alt+A does nothing");
        window.Close();
    }
}

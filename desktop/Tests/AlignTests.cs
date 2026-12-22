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
            bool handled = window.EditKey(key, ModifierKeys.Alt);
            Check(handled && w.RectOf("mute") == LayerGeometry.Align(mute, frame, align) && w.RectOf("volume") == LayerGeometry.Align(volume, frame, align) &&
                w.Selected.Count == 2, $"Alt+{key}: {align} for the selected group");
            var bounds = w.SelectionBounds!.Value;
            Check(((FieldPair)window.InspectorSections[0].Rows[0]).LeftValue == bounds.X.ToString() &&
                ((FieldPair)window.InspectorSections[0].Rows[0]).RightValue == bounds.Y.ToString(), $"Alt+{key}: the card shows the new common frame");
            window.EditKey(Key.Z, ModifierKeys.Control);
            Check(w.Document.Serialize() == untouched && w.Selected.Count == 2, $"Alt+{key}: Ctrl+Z returns the group");
        }
        Check(!window.EditKey(Key.Q, ModifierKeys.Alt) && !w.CanUndo, "another Alt key is not an alignment");
        w.Select("mute");
        window.EditKey(Key.D, ModifierKeys.Alt);
        Check(w.RectOf("mute") == mute with { X = w.Size.Width - mute.Width } && w.Undo(), "Alt+D on one layer: to the right edge of the screen");
        w.SetMode(EditorMode.Logic);
        Check(!window.EditKey(Key.A, ModifierKeys.Alt) && !w.CanUndo, "Logic: Alt+A does nothing");
        w.SetMode(EditorMode.Design);
        w.Select(null);
        Check(!window.EditKey(Key.A, ModifierKeys.Alt) && !w.CanUndo, "nothing selected: Alt+A does nothing");
        window.Close();
    }
}

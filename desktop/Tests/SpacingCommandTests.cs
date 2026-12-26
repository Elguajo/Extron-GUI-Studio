using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-010, 05-095: the gap commands in the window. The operation itself is checked in CoreTests/SpacingTests.cs.
internal static partial class Program
{
    static void CheckSpacingCommands()
    {
        var window = new EditorWindow();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        w.SelectMany(["mute", "volume"]);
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
        window.Close();
    }
}

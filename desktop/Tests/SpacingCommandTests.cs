using System.Windows.Input;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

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
        CheckGapMenu(window);
        window.Close();
    }

    // Every line of Layer › Gaps gives what the document's own operation gives, as one undo step
    static void CheckGapMenu(EditorWindow window)
    {
        var w = window.Session;
        var menu = window.MainMenu.Entries().OfType<CommandMenu>().First(one => one.Id == "LayerMenu").Entries().OfType<CommandMenu>().First(one => one.Id == "GapMenu");
        Check(string.Join(" ", menu.Entries().Select(entry => entry is Command command ? command.Id : "|")) ==
            "SpaceHorizontal GapMoreHorizontal GapLessHorizontal GapNoneHorizontal | SpaceVertical GapMoreVertical GapLessVertical GapNoneVertical",
            "gap menu: four commands each way, a line between");
        w.SetMode(EditorMode.Design);
        w.SelectMany(["title", "mute", "volume"]);
        string untouched = w.Document.Serialize();
        Check(!w.CanUndo, "gap menu: starts from a clean history");
        Check(SpacingCommands.Step(1, ModifierKeys.None) == 1 && SpacingCommands.Step(-1, ModifierKeys.Alt) == -1 &&
            SpacingCommands.Step(1, ModifierKeys.Shift) == 10 && SpacingCommands.Step(-1, ModifierKeys.Shift | ModifierKeys.Control) == -10, "gap menu: a step is 1 px, with Shift 10 px");
        foreach (var (axis, key, size) in new[] { (LayerAxis.Horizontal, Key.H, w.Size.Width), (LayerAxis.Vertical, Key.V, w.Size.Height) })
        {
            var keys = ModifierKeys.Control | ModifierKeys.Alt;
            Check(window.CommandOf("Space" + axis).Has(key, keys) &&
                new[] { "GapMore", "GapLess", "GapNone" }.All(id => window.CommandOf(id + axis).Shortcuts.Count == 0), $"gap menu: only equal {axis} gaps have a key");
            foreach (var (id, by) in new (string, int?)[] { ("Space", null), ("GapMore", 1), ("GapLess", -1), ("GapNone", -size) })
            {
                string expected = (by is { } step ? w.Document.StepGaps(w.Selected, axis, step) : w.Document.SpaceLayers(w.Selected, axis)).Serialize();
                var command = window.CommandOf(id + axis);
                bool ran = command.Run();
                Check(ran && expected != untouched && w.Document.Serialize() == expected && w.Selected.Count == 3, $"gap menu: {id}{axis} gives the document's own result");
                Check(w.Undo() && !w.CanUndo && w.Document.Serialize() == untouched, $"gap menu: {id}{axis} is one undo step");
            }
        }
        var all = menu.Entries().OfType<Command>().ToList();
        w.SelectMany(["mute", "volume"]);
        Check(all.Where(command => command.Can).Select(command => command.Id).SequenceEqual(["GapMoreHorizontal", "GapLessHorizontal", "GapNoneHorizontal", "GapMoreVertical"]),
            "gap menu: two layers that overlap down the page have no equal gaps and come no closer that way");
        w.SelectMany(["title", "mute", "volume"]);
        w.SetMode(EditorMode.Logic);
        Check(!all.Any(command => command.Run()) && !w.CanUndo && w.Document.Serialize() == untouched, "gap menu: Logic runs none of it");
        w.SetMode(EditorMode.Design);
    }
}

using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-071, 05-075, 05-076, 05-096: group, lock and hide in the window. The operations are checked in CoreTests.
internal static partial class Program
{
    static void CheckLayerStateCommands()
    {
        const ModifierKeys ctrl = ModifierKeys.Control, alt = ModifierKeys.Alt, shift = ModifierKeys.Shift;
        var window = new EditorWindow();
        var w = window.Session;
        string[] two = ["mute", "volume"], all = ["GroupLayers", "UngroupLayers", "LockLayer", "HideLayer", "UnlockAll", "ShowAll"];
        string Can() => string.Join(" ", all.Where(id => window.CommandOf(id).Can));
        string Named(string id) => window.CommandOf(id).Text;
        Check(LinesOf(window).Contains("GroupOrder | GroupLayers UngroupLayers | LockLayer HideLayer UnlockAll ShowAll | RenameLayer", StringComparison.Ordinal), "layer menu: groups, then lock and hide, after the order");
        CheckLine(window, "layer menu", "GroupLayers", two, (d, keys) => d.GroupLayers(keys), Key.G, ctrl);
        CheckLine(window, "layer menu", "LockLayer", two, (d, keys) => d.LockLayers(keys, true), Key.D2, ctrl);
        CheckLine(window, "layer menu", "HideLayer", two, (d, keys) => d.HideLayers(keys, true), Key.D3, ctrl);

        w.Select(null);
        Check(Can() == "", "layer menu: nothing selected, nothing locked or hidden");
        w.Select("mute");
        Check(Can() == "LockLayer HideLayer", "layer menu: one layer has no group to make");

        w.SelectMany(two);
        window.CommandOf("GroupLayers").Run();
        Check(Can() == "UngroupLayers LockLayer HideLayer", "layer menu: a whole group is not grouped again");
        CheckLine(window, "layer menu", "UngroupLayers", two, (d, keys) => d.UngroupLayers(keys), Key.G, ctrl | shift);
        Check(w.Undo() && !w.CanUndo, "layer menu: the group itself is one undo step");

        w.SelectMany(two);
        window.CommandOf("LockLayer").Run();
        Check(Named("LockLayer") == Loc.T("UnlockLayer") && Can() == "GroupLayers LockLayer HideLayer UnlockAll", "layer menu: a locked layer is offered to unlock");
        CheckLine(window, "layer menu, locked", "LockLayer", two, (d, keys) => d.LockLayers(keys, false), Key.D2, ctrl);
        CheckLine(window, "layer menu, locked", "UnlockAll", ["title"], (d, _) => d.LockLayers(two, false), Key.D2, ctrl | alt);
        Check(w.Undo() && Named("LockLayer") == Loc.T("LockLayer"), "layer menu: unlocked again by undo");

        w.SelectMany(two);
        window.CommandOf("HideLayer").Run();
        w.SelectMany(two);
        Check(Named("HideLayer") == Loc.T("ShowLayer") && window.CommandOf("ShowAll").Can, "layer menu: a hidden layer is offered to show");
        CheckLine(window, "layer menu, hidden", "HideLayer", two, (d, keys) => d.HideLayers(keys, false), Key.D3, ctrl);
        CheckLine(window, "layer menu, hidden", "ShowAll", ["title"], (d, _) => d.HideLayers(two, false), Key.D3, ctrl | alt);
        Check(w.Undo() && Named("HideLayer") == Loc.T("HideLayer") && !w.CanUndo, "layer menu: shown again by undo");
        CheckAway(window, "layer menu", two, all);
        window.Close();
    }
}

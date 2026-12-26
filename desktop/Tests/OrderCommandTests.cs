using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-014, 05-096: Layer order in the window. The operations are checked in CoreTests/OperationTests.cs.
internal static partial class Program
{
    static void CheckOrderCommands()
    {
        const ModifierKeys ctrl = ModifierKeys.Control, shift = ModifierKeys.Shift;
        var window = new EditorWindow();
        var w = window.Session;
        string[] all = ["BringToFront", "BringForward", "SendBackward", "SendToBack"];
        Check(LinesOf(window, "GroupOrder") == string.Join(" ", all), "order menu: front, forward, backward, back");
        foreach (string[] layers in new string[][] { ["title"], ["title", "mute"] })
        {
            string group = $"order menu, {string.Join(" and ", layers)}";
            CheckLine(window, group, "BringToFront", layers, (d, keys) => d.StackLayers(keys, front: true), Key.OemCloseBrackets, ctrl | shift);
            CheckLine(window, group, "BringForward", layers, (d, keys) => d.StepLayers(keys, forward: true), Key.OemCloseBrackets, ctrl);
            CheckLine(window, group, "SendBackward", layers, (d, keys) => d.StepLayers(keys, forward: false), Key.OemOpenBrackets, ctrl);
            CheckLine(window, group, "SendToBack", layers, (d, keys) => d.StackLayers(keys, front: false), Key.OemOpenBrackets, ctrl | shift);
        }
        string Can() => string.Join(" ", all.Where(id => window.CommandOf(id).Can));
        var order = w.Screen("home").Layers;
        w.Select(order[^1].Key);
        Check(Can() == "SendBackward SendToBack", "order menu: the front layer only goes back");
        w.Select(order[0].Key);
        Check(Can() == "BringToFront BringForward", "order menu: the back layer only comes forward");
        w.SelectAll();
        Check(Can() == "", "order menu: all the layers have nowhere to go");
        w.Select(null);
        Check(Can() == "", "order menu: nothing selected");
        CheckAway(window, "order menu", ["title"], all);
        window.Close();
    }
}

using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// Layer order: one layer or all the way, to the front or to the back (05-014)
internal static class OrderCommands
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["BringToFront"] = ("Bring to front", "На передний план"),
        ["BringForward"] = ("Bring forward", "На слой выше"),
        ["SendBackward"] = ("Send backward", "На слой ниже"),
        ["SendToBack"] = ("Send to back", "На задний план"),
    };

    internal static CommandMenu Create(Func<bool, bool> canReorder, Action<bool> step, Action<bool> stack)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, shift = ModifierKeys.Shift;
        Command Ordered(string id, bool up, Action<bool> move, ModifierKeys modifiers) => new(id, () => move(up), () => canReorder(up),
            new Shortcut(up ? Key.OemCloseBrackets : Key.OemOpenBrackets, modifiers));

        return new CommandMenu("GroupOrder",
            Ordered("BringToFront", true, stack, ctrl | shift), Ordered("BringForward", true, step, ctrl),
            Ordered("SendBackward", false, step, ctrl), Ordered("SendToBack", false, stack, ctrl | shift));
    }
}

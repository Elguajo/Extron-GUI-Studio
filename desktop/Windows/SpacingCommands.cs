using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The gaps between the selected layers: shared out equally, larger, smaller, none (GUI Designer's Horizontal and
// Vertical Spacing, 05-057)
internal static class SpacingCommands
{
    internal static CommandMenu Create(Func<bool> canSpace, Action<LayerAxis> space,
        Func<LayerAxis, int, bool> canStep, Action<LayerAxis, int> step, Action<LayerAxis> remove)
    {
        IEnumerable<object?> Along(LayerAxis axis, Key key) =>
        [
            new Command("Space" + axis, () => space(axis), canSpace, new Shortcut(key, ModifierKeys.Control | ModifierKeys.Alt)),
            new Command("GapMore" + axis, () => step(axis, Step(1, Keyboard.Modifiers)), () => canStep(axis, 1)),
            new Command("GapLess" + axis, () => step(axis, Step(-1, Keyboard.Modifiers)), () => canStep(axis, -1)),
            new Command("GapNone" + axis, () => remove(axis), () => canStep(axis, -1))
        ];

        return new CommandMenu("GapMenu", [.. Along(LayerAxis.Horizontal, Key.H), null, .. Along(LayerAxis.Vertical, Key.V)]);
    }

    // The arrows' steps: 1 px, with Shift 10 px
    internal static int Step(int sign, ModifierKeys held) => sign * (held.HasFlag(ModifierKeys.Shift) ? 10 : 1);
}

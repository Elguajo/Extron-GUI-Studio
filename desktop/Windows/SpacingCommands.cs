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
        Command Spaced(LayerAxis axis, Key key) => new("Space" + axis, () => space(axis), canSpace, new Shortcut(key, ModifierKeys.Control | ModifierKeys.Alt));
        Command Wider(LayerAxis axis) => new("GapMore" + axis, () => step(axis, Step(1)), () => canStep(axis, 1));
        Command Closer(LayerAxis axis) => new("GapLess" + axis, () => step(axis, Step(-1)), () => canStep(axis, -1));
        Command Touching(LayerAxis axis) => new("GapNone" + axis, () => remove(axis), () => canStep(axis, -1));

        return new CommandMenu("GapMenu",
            Spaced(LayerAxis.Horizontal, Key.H), Wider(LayerAxis.Horizontal), Closer(LayerAxis.Horizontal), Touching(LayerAxis.Horizontal), null,
            Spaced(LayerAxis.Vertical, Key.V), Wider(LayerAxis.Vertical), Closer(LayerAxis.Vertical), Touching(LayerAxis.Vertical));
    }

    // The arrows' steps: 1 px, with Shift 10 px
    private static int Step(int sign) => sign * (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1);
}

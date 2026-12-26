using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

internal static class AlignmentCommands
{
    internal static (CommandMenu Selection, CommandMenu Screen) Create(Func<bool> canAlign, Action<LayerAlign, bool> align)
    {
        Command Aligned(LayerAlign direction, Key key) => new("Align" + direction, () => align(direction, false), canAlign, new Shortcut(key, ModifierKeys.Alt));
        Command ToScreen(LayerAlign direction) => new("Screen" + direction, () => align(direction, true), canAlign);

        return (
            new CommandMenu("AlignMenu",
                Aligned(LayerAlign.Left, Key.A), Aligned(LayerAlign.HorizontalCenter, Key.H), Aligned(LayerAlign.Right, Key.D), null,
                Aligned(LayerAlign.Top, Key.W), Aligned(LayerAlign.VerticalCenter, Key.V), Aligned(LayerAlign.Bottom, Key.S)),
            new CommandMenu("ScreenAlignMenu",
                ToScreen(LayerAlign.Left), ToScreen(LayerAlign.HorizontalCenter), ToScreen(LayerAlign.Right), null,
                ToScreen(LayerAlign.Top), ToScreen(LayerAlign.VerticalCenter), ToScreen(LayerAlign.Bottom)));
    }
}

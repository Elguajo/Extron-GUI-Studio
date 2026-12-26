using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

internal static class AlignmentCommands
{
    internal static (CommandMenu Selection, CommandMenu Screen) Create(Func<bool> canAlign, Action<LayerAlign, bool> align)
    {
        CommandMenu Menu(bool toScreen)
        {
            string prefix = toScreen ? "Screen" : "Align";
            Command Entry(LayerAlign direction, Key key) => new(prefix + direction,
                () => align(direction, toScreen), canAlign, toScreen ? [] : [new Shortcut(key, ModifierKeys.Alt)]);

            return new CommandMenu(toScreen ? "ScreenAlignMenu" : "AlignMenu",
                Entry(LayerAlign.Left, Key.A), Entry(LayerAlign.HorizontalCenter, Key.H), Entry(LayerAlign.Right, Key.D), null,
                Entry(LayerAlign.Top, Key.W), Entry(LayerAlign.VerticalCenter, Key.V), Entry(LayerAlign.Bottom, Key.S));
        }

        return (Menu(toScreen: false), Menu(toScreen: true));
    }
}

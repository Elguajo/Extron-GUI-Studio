using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

internal static class AlignmentCommands
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["AlignMenu"] = ("Align", "Выровнять"),
        ["ScreenAlignMenu"] = ("Align to screen", "Выровнять по экрану"),
        ["AlignLeft"] = ("Align left", "По левому краю"),
        ["AlignHorizontalCenter"] = ("Align horizontal centers", "По центру горизонтально"),
        ["AlignRight"] = ("Align right", "По правому краю"),
        ["AlignTop"] = ("Align top", "По верхнему краю"),
        ["AlignVerticalCenter"] = ("Align vertical centers", "По центру вертикально"),
        ["AlignBottom"] = ("Align bottom", "По нижнему краю"),
        ["ScreenLeft"] = ("To the left of the screen", "К левому краю экрана"),
        ["ScreenHorizontalCenter"] = ("To the horizontal center of the screen", "К центру экрана по горизонтали"),
        ["ScreenRight"] = ("To the right of the screen", "К правому краю экрана"),
        ["ScreenTop"] = ("To the top of the screen", "К верхнему краю экрана"),
        ["ScreenVerticalCenter"] = ("To the vertical center of the screen", "К центру экрана по вертикали"),
        ["ScreenBottom"] = ("To the bottom of the screen", "К нижнему краю экрана"),
    };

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

using System.Windows.Input;
using Editor.Core.Model;

namespace Editor.Windows;

// A quarter turn and the two mirror images of what is selected, with Figma's keys (05-126)
internal static class TurnCommands
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["GroupTurn"] = ("Rotate and flip", "Повернуть и отразить"),
        ["RotateRight"] = ("Rotate 90° right", "Повернуть на 90° вправо"),
        ["FlipHorizontal"] = ("Flip horizontal", "Отразить по горизонтали"),
        ["FlipVertical"] = ("Flip vertical", "Отразить по вертикали"),
        // The row of the inspector, and why its button is dimmed
        ["TurnKey"] = ("Rotation", "Поворот"),
        ["LooksSame"] = ("nothing would change", "ничего не изменится"),
    };

    internal static CommandMenu Create(Func<LayerTurn, bool> canTurn, Action<LayerTurn> turn)
    {
        Command Turned(string id, LayerTurn way, params Shortcut[] keys) => new(id, () => turn(way), () => canTurn(way), keys);

        return new CommandMenu("GroupTurn", Turned("RotateRight", LayerTurn.Right),
            Turned("FlipHorizontal", LayerTurn.FlipHorizontal, new Shortcut(Key.H, ModifierKeys.Shift)),
            Turned("FlipVertical", LayerTurn.FlipVertical, new Shortcut(Key.V, ModifierKeys.Shift)));
    }
}

using Editor.Core.Model;

namespace Editor.Windows;

// The width, the height or both of the key object or else the layer chosen first, for all selected (05-058)
internal static class SizeCommands
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["GroupSize"] = ("Size", "Размер"),
        ["SameSize"] = ("Same size", "Одинаковый размер"),
        ["SameWidth"] = ("Same width", "Одинаковая ширина"),
        ["SameHeight"] = ("Same height", "Одинаковая высота"),
    };

    internal static CommandMenu Create(Func<bool> canMatch, Action<LayerAxis?> match)
    {
        Command Same(string id, LayerAxis? axis) => new(id, () => match(axis), canMatch);

        return new CommandMenu("GroupSize", Same("SameWidth", LayerAxis.Horizontal), Same("SameHeight", LayerAxis.Vertical), Same("SameSize", null));
    }
}

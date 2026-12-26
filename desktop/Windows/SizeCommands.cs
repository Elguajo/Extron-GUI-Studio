using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The width, the height or both of the layer chosen first, for all selected (05-058)
internal static class SizeCommands
{
    internal static CommandMenu Create(Func<bool> canMatch, Action<LayerAxis?> match)
    {
        Command Same(string id, LayerAxis? axis) => new(id, () => match(axis), canMatch);

        return new CommandMenu("GroupSize", Same("SameWidth", LayerAxis.Horizontal), Same("SameHeight", LayerAxis.Vertical), Same("SameSize", null));
    }
}

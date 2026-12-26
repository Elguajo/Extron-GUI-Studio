using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// Tidy up: a row, a column or a grid of what is selected (05-058)
internal static class TidyCommands
{
    internal static CommandMenu Create(Func<TidyShape, bool> canTidy, Action<TidyShape> tidy)
    {
        Command Tidied(TidyShape shape) => new("Tidy" + shape, () => tidy(shape), () => canTidy(shape));

        return new CommandMenu("GroupTidy", Tidied(TidyShape.Row), Tidied(TidyShape.Column), Tidied(TidyShape.Grid));
    }
}

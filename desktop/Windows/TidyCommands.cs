using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// Tidy up: a row, a column or a grid of what is selected (05-058)
internal static class TidyCommands
{
    internal static readonly Dictionary<string, (string En, string Ru)> Texts = new()
    {
        ["GroupTidy"] = ("Tidy up", "Навести порядок"),
        ["TidyRow"] = ("Tidy into a row", "Выстроить в ряд"),
        ["TidyColumn"] = ("Tidy into a column", "Выстроить в столбец"),
        ["TidyGrid"] = ("Tidy into a grid", "Выстроить сеткой"),
    };

    internal static CommandMenu Create(Func<TidyShape, bool> canTidy, Action<TidyShape> tidy)
    {
        Command Tidied(TidyShape shape) => new("Tidy" + shape, () => tidy(shape), () => canTidy(shape));

        return new CommandMenu("GroupTidy", Tidied(TidyShape.Row), Tidied(TidyShape.Column), Tidied(TidyShape.Grid));
    }
}

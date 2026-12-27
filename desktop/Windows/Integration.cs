namespace Editor.Windows;

// A device maker's format in the editor: integrations/<name>, compiled into the editions whose edition.json names it
// (docs/architecture.ru.md). It knows the editor, the editor knows only this: the commands it adds to the menu and its
// words. What it needs to keep in a project stands in "integrations" of the project, by the same name.
public interface IIntegration
{
    string Name { get; }

    // key → (English, Russian), as in Loc. They come before the editor's own, so a maker's word may replace a general one.
    IReadOnlyDictionary<string, (string En, string Ru)> Texts { get; }

    IEnumerable<Command> Commands(EditorWindow window);
}

internal static class Integration
{
    // The tests put one of theirs in here
    public static Dictionary<string, IIntegration> All { get; } = typeof(Integration).Assembly.GetTypes()
        .Where(type => type.IsClass && !type.IsAbstract && typeof(IIntegration).IsAssignableFrom(type))
        .Select(type => (IIntegration)Activator.CreateInstance(type)!).ToDictionary(one => one.Name);

    public static IEnumerable<IIntegration> Current => Edition.Current.Integrations.Select(name => All[name]);
}

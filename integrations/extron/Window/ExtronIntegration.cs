using System.Windows.Input;
using Editor.Windows;

namespace Extron.Studio;

// What Extron GUI Studio adds to the common editor: the export to GDL and its words
public sealed class ExtronIntegration : IIntegration
{
    public string Name => "extron";

    public IReadOnlyDictionary<string, (string En, string Ru)> Texts => ExtronTexts.All;

    // Not before the project has its panel
    public IEnumerable<Command> Commands(EditorWindow window) =>
        [new Command("ExportCommand", () => Export(window), () => !window.WelcomeOpen && !window.Session.Blank, new Shortcut(Key.E, ModifierKeys.Control | ModifierKeys.Alt)) { Icon = "IconExport" }];

    private static void Export(EditorWindow window) =>
        Dialog.ShowOver(window, new ExportWindow(window.Session.Document, window.ProjectPath) { Owner = window, Icon = window.Icon });
}

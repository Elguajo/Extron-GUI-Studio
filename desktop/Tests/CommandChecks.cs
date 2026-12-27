using System.Windows.Input;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

// 05-096: what the checks of every command group in Layer share
internal static partial class Program
{
    // The ids of Layer or of one menu in it, "|" for a line
    static string LinesOf(EditorWindow window, string? id = null)
    {
        var layer = window.MainMenu.Entries().OfType<CommandMenu>().First(menu => menu.Id == "LayerMenu");
        var lines = id is null ? layer : layer.Entries().OfType<CommandMenu>().First(menu => menu.Id == id);
        return string.Join(" ", lines.Entries().Select(entry => entry switch { Command command => command.Id, CommandMenu menu => menu.Id, _ => "|" }));
    }

    // A line of the menu gives what the document's own operation gives, as one undo step, and its key does the same
    static void CheckLine(EditorWindow window, string group, string id, string[] layers, Func<StudioDocument, IReadOnlyList<string>, StudioDocument> own,
        Key key = Key.None, ModifierKeys modifiers = ModifierKeys.None)
    {
        var w = window.Session;
        var command = window.CommandOf(id);
        w.SelectMany(layers);
        string before = w.Document.Serialize(), expected = own(w.Document, w.Selected).Serialize();
        Check(command.Run() && expected != before && w.Document.Serialize() == expected, $"{group}: {id} gives the document's own result");
        Check(w.Undo() && w.Document.Serialize() == before, $"{group}: {id} is one undo step");
        if (key == Key.None) { Check(command.Shortcuts.Count == 0, $"{group}: {id} has no key"); return; }
        w.SelectMany(layers);
        Check(command.Shortcuts.Count == 1 && window.EditKey(key, modifiers) && w.Document.Serialize() == expected && w.Undo() && w.Document.Serialize() == before,
            $"{group}: {command.Keys} does what {id} does");
    }

    // None of these runs: not in Logic, not on the start screen
    static void CheckAway(EditorWindow window, string group, string[] layers, params string[] ids)
    {
        var w = window.Session;
        string before = w.Document.Serialize();
        w.SelectMany(layers);
        w.SetMode(EditorMode.Logic);
        Check(!ids.Any(id => window.CommandOf(id).Run()) && w.Document.Serialize() == before, $"{group}: Logic runs none of it");
        w.SetMode(EditorMode.Design);
        w.SelectMany(layers);
        window.CommandOf("StartScreen").Run();
        Check(window.WelcomeOpen && !ids.Any(id => window.CommandOf(id).Run()) && w.Document.Serialize() == before, $"{group}: the start screen runs none of it");
    }
}

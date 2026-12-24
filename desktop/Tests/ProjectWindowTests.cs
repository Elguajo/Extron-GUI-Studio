using System.IO;
using System.Windows;
using System.Windows.Controls;
using Extron.Studio.Core;
using Extron.Studio.Windows;

internal static partial class Program
{
    static void CheckProjectWindow(string dir)
    {
        var file = Path.Combine(dir, "Meeting.studio.json");
        var copy = Path.Combine(dir, "Meeting-copy.studio.json");
        var window = new EditorWindow(null);
        Check(window.WelcomeOpen && ((UIElement)window.FindName("Workspace")).Visibility == Visibility.Collapsed,
            "start screen hides the workspace");
        window.CreateProject(file, "tlp-pro-300m-portrait");
        var session = window.Session;
        Check(!window.WelcomeOpen && session.Document.Name == "Meeting" && session.Size.Width == 320 &&
            !window.Modified && File.Exists(file), "new portrait project takes its name from the file");
        session.AddLayer("button", new PixelRect(10, 20, 120, 42));
        window.FlushDraft();
        Check(window.Modified && window.Title.StartsWith('*') && Directory.GetFiles(dir, ".Meeting.*.draft").Length == 1,
            "editor marks edits and saves a separate draft");
        session.Undo();
        Check(!window.Modified && Directory.GetFiles(dir, ".Meeting.*.draft").Length == 0,
            "undo back to disk clears draft and mark");
        session.Redo();
        window.SaveProject();
        var saved = session.Document.Serialize();
        Check(!window.Modified && session.CanUndo && StudioDocument.Read(File.ReadAllText(file)).Serialize() == saved,
            "saving preserves history and the current layout");
        window.ShowWelcome();
        Check(((ItemsControl)window.FindName("RecentList")).Items.Count > 0, "start screen lists saved projects");
        window.CloseTab(window.Project!);
        window.Open(file);
        Check(window.Session.Document.Serialize() == saved && !window.Session.CanUndo, "reopen restores the saved document in a fresh session");
        Reject(() => window.Open(file + ".missing"), "missing project does not open");
        Check(window.Session.Document.Serialize() == saved, "failed open keeps the current document");
        using (var other = ProjectFile.Open(file))
            other.Save(other.Saved.WithOfflinePage(true));
        window.Session.AddScreen(false);
        Reject(() => window.SaveProject(), "a second writer cannot be overwritten by the editor");
        Reject(() => window.SaveProject(file), "save as never overwrites an existing file");
        var mine = window.Session.Document.Serialize();
        window.SaveProject(copy);
        Check(!window.Modified && File.ReadAllText(file) != File.ReadAllText(copy) &&
            StudioDocument.Read(File.ReadAllText(copy)).Serialize() == mine && AppSettings.Current.LastProject == copy,
            "save as switches the active file after a conflict");
        window.Close();

        using (var crashed = ProjectFile.Open(copy)) crashed.KeepDraft(crashed.Saved.WithOfflinePage(true));
        File.AppendAllText(copy, " ");
        var recovery = new EditorWindow(copy);
        var draft = recovery.Recovered.Single();
        recovery.RestoreDraft(draft);
        Check(draft.Stale && recovery.Modified && recovery.Session.Document.Serialize() == draft.Document.Serialize() &&
            StudioDocument.Read(File.ReadAllText(copy)).Serialize() == mine,
            "recovering a stale draft leaves the saved version unchanged");
        Reject(() => recovery.SaveProject(), "a stale draft must be saved as a copy");
        recovery.Session.AddScreen(false);
        recovery.FlushDraft();
        var side = Directory.GetFiles(dir, ".Meeting-copy.studio.json.*.draft").Single();
        var secondCrash = File.ReadAllBytes(side);
        recovery.SaveProject(Path.Combine(dir, "recovered.studio.json"));
        recovery.Close();
        File.WriteAllBytes(side, secondCrash);
        using (var reopened = ProjectFile.Open(copy))
        {
            Check(reopened.Recovered.Single().Stale, "a second crash does not make a stale draft safe to overwrite");
            reopened.DiscardRecovered();
        }

        var sample = new EditorWindow();
        sample.Session.AddScreen(false);
        Reject(() => sample.SaveProject(), "installed Home sample requires a copy");
        sample.SaveProject(Path.Combine(dir, "Home-copy.studio.json"));
        sample.Close();
    }
}

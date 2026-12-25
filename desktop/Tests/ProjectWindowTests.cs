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
            "home page hides the workspace");
        window.CreateProject(file, "tlp-pro-300m-portrait");
        var session = window.Session;
        Check(!window.WelcomeOpen && session.Document.Name == "Meeting" && session.Size.Width == 320 &&
            !window.Modified && File.Exists(file), "new portrait project takes its name from the file");
        session.AddLayer("button", new PixelRect(10, 20, 120, 42));
        window.FlushDraft();
        Check(window.Modified && window.Title.StartsWith('*') && Directory.GetFiles(dir, ".Meeting.*.draft").Length == 1,
            "editor marks edits and saves a separate draft");
        _ = window.KeepDraft();  // the timer's, still under way when the project is saved
        session.Undo();
        Check(!window.Modified && Directory.GetFiles(dir, ".Meeting.*.draft").Length == 0,
            "undo back to disk clears draft and mark");
        session.Redo();
        window.SaveProject();
        var saved = session.Document.Serialize();
        Check(!window.Modified && session.CanUndo && StudioDocument.Read(File.ReadAllText(file)).Serialize() == saved,
            "saving preserves history and the current layout");
        window.ShowWelcome();
        Check(window.FilesShown.Any(one => one.Path == file), "home page lists saved projects");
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

        // 06-007: a project's own extension. The older one opens and is saved in place, "Save as" moves on to .sgdl
        string older = Path.Combine(dir, "Older.studio.json"), own = Path.Combine(dir, "Older.sgdl");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json"), older);
        string before = File.ReadAllText(older);
        var formats = new EditorWindow(older);
        formats.Session.Select("open-audio");
        formats.Session.Nudge(3, 0);
        string moved = formats.Session.Document.Serialize();
        formats.SaveProject(own);
        Check(File.ReadAllText(older) == before && StudioDocument.Read(File.ReadAllText(own)).Serialize() == moved && !formats.Modified &&
            formats.Project!.Name == "Older" && formats.Title.StartsWith("Older.sgdl") && AppSettings.Current.LastProject == own,
            "sgdl: a .studio.json project saved as .sgdl keeps everything in it, the older file stays as it was");
        formats.Session.Nudge(2, 0);
        formats.FlushDraft();
        bool draft1 = Directory.GetFiles(dir, ".Older.sgdl.*.draft").Length == 1;
        formats.SaveProject();
        moved = formats.Session.Document.Serialize();
        formats.CloseTab(formats.Project!);
        formats.Open(own);
        Check(draft1 && Directory.GetFiles(dir, ".Older.*.draft").Length == 0 && formats.Session.Document.Serialize() == moved, "sgdl: draft, save and reopen");
        formats.Open(older);
        formats.Session.Select("open-audio");
        formats.Session.Nudge(1, 0);
        formats.SaveProject();
        Check(formats.Projects.Count == 2 && formats.Project!.File!.Path == older && File.ReadAllText(older) != before, "sgdl: a .studio.json project is still saved in place");
        formats.Close();
        var made = new EditorWindow(null);
        made.CreateProject(Path.Combine(dir, "Fresh.sgdl"), "tlp-pro-1025m");
        Check(made.Session.Document.Name == "Fresh" && ProjectFile.IsProject(made.Project!.File!.Path), "sgdl: a new project takes its name from the file");
        made.Close();
        string Target(string name, bool json = false) => EditorWindow.TargetName(name, json);
        Check(Target("Room") == "Room.sgdl" && Target("Room.v2") == "Room.v2.sgdl" && Target("Room.SGDL") == "Room.SGDL" && Target("Room.gdl") == "Room.gdl.sgdl" &&
            Target("Room.studio.json") == "Room.studio.json" && Target("Room", true) == "Room.studio.json" && Target("Room.sgdl", true) == "Room.studio.json",
            "sgdl: the name in the save window gets .sgdl, or .studio.json when that is chosen");
        Check(new[] { "en", "ru" }.All(language => { Loc.Instance.Language = language; return Loc.T("SaveFilter").Split('|') is { Length: 4 } save && save[1] == "*.sgdl" &&
            Loc.T("Filter").Split('|') is { Length: 2 } open && open[1] == "*.sgdl;*.json"; }), "sgdl: both kinds are offered to open and to save");
        Loc.Instance.Language = AppSettings.Current.Language;
        var package = new ExportWindow(StudioDocument.Read(File.ReadAllText(own)), own);
        // The button's own value: without ExporterKit its whole section is off, as on GitHub
        var source = (TextBox)package.FindName("SourcePath");
        bool Takes(string file) { source.Text = file; return Equals(((Button)package.FindName("SavePackage")).ReadLocalValue(UIElement.IsEnabledProperty), true); }
        Check(source.Text == own && !Takes("Older.gdl") && Takes(own), "sgdl: the export window takes it as a source");
        package.Close();

        var sample = new EditorWindow();
        sample.Session.AddScreen(false);
        Reject(() => sample.SaveProject(), "installed Home sample requires a copy");
        sample.SaveProject(Path.Combine(dir, "Home-copy.studio.json"));
        sample.Close();
    }
}

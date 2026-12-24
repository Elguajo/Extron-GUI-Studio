using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Microsoft.Win32;

namespace Extron.Studio.Windows;

public partial class EditorWindow
{
    private ProjectFile? project => tab?.File;
    private string path => project?.Path ?? "";
    private bool copyOnly => tab is { CopyOnly: true } or { File: null };
    private bool canResume => tab is not null;
    private readonly DispatcherTimer draftTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private static readonly string Samples = Path.Combine(AppContext.BaseDirectory, "Samples");
    // New projects not saved to a file yet
    private static string SpareFolder => Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Untitled");
    private static bool Sample(string file)
    {
        string full = Path.GetFullPath(file);
        return string.Equals(full, Path.Combine(Samples, "Home.json"), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(full, Path.Combine(Samples, "Audio.studio.json"), StringComparison.OrdinalIgnoreCase);
    }
    public bool WelcomeOpen => WelcomeLayer.Visibility == Visibility.Visible;
    public IReadOnlyList<RecoveredDraft> Recovered => project?.Recovered ?? [];
    public bool Modified => tab?.Modified == true;

    public void ShowWelcome()
    {
        if (openField is not null) Surface.Focus();
        ResumeButton.Visibility = canResume ? Visibility.Visible : Visibility.Collapsed;
        var recent = settings.RecentProjects.Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => new { Name = Path.GetFileName(f), Path = f }).ToArray();
        RecentList.ItemsSource = recent;
        EmptyRecent.Visibility = recent.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Workspace.Visibility = Visibility.Collapsed;
        WelcomeLayer.Visibility = Visibility.Visible;
        WelcomeLayer.ScrollToTop();
        Title = "Extron GUI Studio";
        ShowTopBar();
    }

    private void ResumeClick(object sender, RoutedEventArgs e) => CloseWelcome();

    private void CloseWelcome()
    {
        WelcomeLayer.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        UpdateCaption();
        Surface.Focus();
    }

    private void RecentClick(object sender, RoutedEventArgs e) => TryOpen((string)((Button)sender).Tag);
    private void SampleClick(object sender, RoutedEventArgs e) => TryOpen(Path.Combine(Samples, (string)((Button)sender).Tag));
    private void OpenClick(object sender, RoutedEventArgs e) => OpenProject();

    private void OpenProject()
    {
        var dialog = new OpenFileDialog { Filter = Loc.T("Filter"), InitialDirectory = InitialFolder };
        if (dialog.ShowDialog(this) == true) TryOpen(dialog.FileName);
    }

    private string? InitialFolder => Path.GetDirectoryName(project is null || Sample(project.Path) ? settings.LastProject : project.Path);

    private string? ChooseTarget(string title)
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.T(title), InitialDirectory = InitialFolder, DefaultExt = ProjectFile.Extension,
            Filter = Loc.T("SaveFilter"), OverwritePrompt = false
        };
        while (dialog.ShowDialog(this) == true)
        {
            string target = TargetName(dialog.FileName, json: dialog.FilterIndex == 2);
            if (!File.Exists(target)) return target;
            Dialog.Ask(this, dialog.Title, Loc.T("NewPath"), Loc.T("Ok"));
        }
        return null;
    }

    // .sgdl unless the person chose or typed the older kind; any other ending is a part of the name
    public static string TargetName(string file, bool json)
    {
        if (json && file.EndsWith(ProjectFile.Extension, StringComparison.OrdinalIgnoreCase)) file = file[..^ProjectFile.Extension.Length];
        return ProjectFile.IsProject(file) ? file : file + (json ? ".studio.json" : ProjectFile.Extension);
    }

    private void NewClick(object sender, RoutedEventArgs e)
    {
        if (ChooseTarget("NewProject") is not { } target) return;
        try { CreateProject(target, (string)((Button)sender).Tag); }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); }
    }

    public void CreateProject(string target, string profile)
    {
        Attach(ProjectFile.Create(target, StudioDocument.Create(profile, NameFrom(target))));
    }

    private static string NameFrom(string file)
    {
        var name = Path.GetFileNameWithoutExtension(file);
        return name.EndsWith(".studio", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name;
    }

    // The app's start. The window is shown first: Loaded comes before that since the top bar became the caption (05-034),
    // and a question asked there, about a draft or a broken file, stood on an empty desktop.
    public void Start(string? file)
    {
        Show();
        RestoreUntitled();
        if (file is not null) TryOpen(file);
    }

    // New projects an ended Studio left unsaved come back as they were, unsaved still
    public void RestoreUntitled()
    {
        foreach (string file in ProjectFile.Abandoned(SpareFolder))
        {
            try
            {
                var spare = ProjectFile.Open(file);
                Attach(new ProjectTab(new EditorSession(spare.Saved), FreeNumber(), spare));
            }
            catch (Exception ex) when (FileError(ex)) { }  // it stays on disk for a person to look at
        }
    }

    private void TryOpen(string file)
    {
        try { Open(file); }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); }
    }

    private static bool FileError(Exception ex) => ex is InvalidDataException or InvalidOperationException
        or System.Text.Json.JsonException or IOException or UnauthorizedAccessException or ArgumentException
        or FormatException or OverflowException or NotSupportedException;

    private void Warn(string text) => Dialog.Ask(this, "Extron GUI Studio", text, Loc.T("Ok"));

    // A project already open is shown as it is, not read again
    public void Open(string file)
    {
        string full = Path.GetFullPath(file);
        if (Projects.FirstOrDefault(one => string.Equals(one.File?.Path, full, StringComparison.OrdinalIgnoreCase)) is not { } open) { LoadProject(file); return; }
        ShowTab(open);
        if (IsLoaded && !Modified) OfferRecovery();
    }

    private void LoadProject(string file)
    {
        var next = Sample(file)
            ? ProjectFile.OpenSample(file, Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Drafts"))
            : ProjectFile.Open(file);
        Attach(next);
        if (IsLoaded) OfferRecovery();
    }

    private void Attach(ProjectFile next) => Attach(new ProjectTab(next, new EditorSession(next.Saved), Sample(next.Path)));

    private void Attach(ProjectTab fresh)
    {
        Leave();
        row.Remove(startTab);
        row.Add(fresh);
        Enter(fresh);
    }

    private void SetSession(EditorSession fresh)
    {
        if (session is not null) session.Changed -= SessionChanged;
        session = fresh;
        layerList = new(session);
        inspector = new(session);
        screenList = new(session, screenList?.PopupsOpen ?? true);
        status = new(session);
        session.Changed += SessionChanged;
    }

    // The project under its new name after "Save as": the old file and its draft are let go
    private void UseFile(ProjectFile next)
    {
        draftTimer.Stop();
        LetGo(tab!);
        tab!.Use(next);
        tab.Observed = session.Document;
        tab.Modified = tab.CopyOnly = tab.StaleDraft = tab.DraftWarning = false;
        Remember();
        UpdateCaption();
    }

    // Nothing of this window stays beside the file
    private void LetGo(ProjectTab closed)
    {
        try
        {
            if (closed.Modified) closed.File?.DiscardDraft();
            DropSpare(closed);
        }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); }
        closed.File?.Dispose();
    }

    private static void DropSpare(ProjectTab of)
    {
        var spare = of.Spare;
        of.Spare = null;
        spare?.Delete();
    }

    // The project shown last is the one reopened at the next start
    private void Remember()
    {
        if (path.Length == 0 || Sample(path)) return;
        var recent = settings.RecentProjects.Prepend(path).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
        if (settings.LastProject == path && recent.SequenceEqual(settings.RecentProjects)) return;
        (settings.LastProject, settings.RecentProjects) = (path, recent);
        settings.Save();
    }

    private void UpdateCaption()
    {
        if (!WelcomeOpen) Title = $"{(Modified ? "* " : "")}{tab?.FileName} — Extron GUI Studio";
        ShowTopBar();
        ShowSaved();
    }

    private void TrackDocument()
    {
        if (tab is null || ReferenceEquals(tab.Observed, session.Document)) return;
        tab.Observed = session.Document;
        tab.Modified = tab.Changed;
        UpdateCaption();
        // Bound the time to the next draft even during continuous edits.
        if (Modified) draftTimer.Start();
        else FlushDraft();
    }

    public void FlushDraft()
    {
        draftTimer.Stop();
        if (tab is null) return;
        try
        {
            if (tab.File is { } file)
            {
                if (Modified) file.KeepDraft(session.Document, stale: tab.StaleDraft);
                else file.DiscardDraft();
            }
            else if (!Modified) DropSpare(tab);
            else if (tab.Spare is { } spare) spare.Save(session.Document);
            else
            {
                Directory.CreateDirectory(SpareFolder);
                tab.Spare = ProjectFile.Create(Path.Combine(SpareFolder, $"{Guid.NewGuid():N}.studio.json"), session.Document);
            }
            tab.DraftWarning = false;
        }
        catch (Exception ex) when (FileError(ex))
        {
            if (!tab.DraftWarning) Warn(Loc.Format("DraftError", ex.Message));
            tab.DraftWarning = true;
        }
    }

    private void OfferRecovery()
    {
        if (project is null) return;
        foreach (var draft in project.Recovered.ToArray())
        {
            var question = Loc.Format("RecoverFile", Path.GetFileName(path), draft.SavedAtUtc.ToLocalTime());
            if (draft.Stale) question += "\n\n" + Loc.T("StaleFile");
            var choice = Dialog.Ask(this, Loc.T("RecoverTitle"), question, Loc.T("Restore"), Loc.T("DeleteDraft"), Loc.T("Later"));
            if (choice == DialogChoice.Cancel) return;
            try
            {
                if (choice == DialogChoice.Primary)
                {
                    RestoreDraft(draft);
                    return;
                }
                project.DiscardRecovered(draft);
            }
            catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); return; }
        }
    }

    public void RestoreDraft(RecoveredDraft draft)
    {
        if (Modified || tab?.File is not { } file || !file.Recovered.Contains(draft)) throw new InvalidOperationException();
        var fresh = new EditorSession(draft.Document);
        file.KeepDraft(draft.Document, draft.Stale);
        tab.Session = fresh;
        SetSession(fresh);
        tab.StaleDraft = draft.Stale;
        tab.CopyOnly |= draft.Stale;
        TrackDocument();
        Fit();
        Refresh();
        file.DiscardRecovered(draft);
    }

    public void SaveProject(string? target = null)
    {
        if (tab is null || (target is null && copyOnly)) throw new InvalidOperationException(Loc.T("SaveAs"));
        if (target is not null)
        {
            var file = tab.File is null ? ProjectFile.Create(target, session.Document.WithName(NameFrom(target))) : ProjectFile.Create(target, session.Document);
            if (tab.File is null) session.Settle(NameFrom(target));
            UseFile(file);
        }
        else
        {
            tab.File!.Save(session.Document);
            draftTimer.Stop();
            tab.Modified = false;
            UpdateCaption();
        }
        UpdateStatus();
    }

    private bool SaveInteractive(bool saveAs = false)
    {
        if (openField is not null) Surface.Focus();
        if (session.Blank) return false;
        try
        {
            if (saveAs || copyOnly)
            {
                if (ChooseTarget("SaveAs") is not { } target) return false;
                SaveProject(target);
            }
            else SaveProject();
            return true;
        }
        catch (ProjectConflictException)
        {
            return Dialog.Ask(this, Loc.T("ConflictTitle"), Loc.T("SaveConflict"), Loc.T("SaveAsNew"), cancel: Loc.T("Cancel"))
                == DialogChoice.Primary && SaveInteractive(true);
        }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); return false; }
    }

    // Unsaved work is asked about with its project in sight
    private bool MayClose(ProjectTab closing)
    {
        if (openField is not null) Surface.Focus();
        if (!closing.Modified) return true;
        ShowTab(closing);
        return Dialog.Ask(this, Loc.T("UnsavedTitle"), Loc.Format("SavePrompt", closing.FileName),
            Loc.T("SaveNow"), Loc.T("DontSave"), Loc.T("Cancel")) switch
        {
            DialogChoice.Primary => SaveInteractive(),
            DialogChoice.Secondary => true,
            _ => false
        };
    }

    // One "Cancel" keeps the window and every project in it, those already answered "Don't save" too
    private void ConfirmClose(object? sender, CancelEventArgs e)
    {
        if (IsLoaded && !Projects.All(MayClose)) { e.Cancel = true; return; }
        foreach (var open in Projects.Where(one => one.Modified))
        {
            try { open.File?.DiscardDraft(); DropSpare(open); }
            catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); e.Cancel = true; return; }
        }
    }
}

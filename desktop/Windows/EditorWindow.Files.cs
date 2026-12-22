using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Extron.Studio.Core;
using Microsoft.Win32;

namespace Extron.Studio.Windows;

public partial class EditorWindow
{
    private ProjectFile? project;
    private StudioDocument? observed;
    private bool copyOnly, staleDraft, draftWarning, canResume;
    private readonly DispatcherTimer draftTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private static readonly string Samples = Path.Combine(AppContext.BaseDirectory, "Samples");
    private static bool Sample(string file)
    {
        string full = Path.GetFullPath(file);
        return string.Equals(full, Path.Combine(Samples, "Home.json"), StringComparison.OrdinalIgnoreCase) ||
            string.Equals(full, Path.Combine(Samples, "Audio.studio.json"), StringComparison.OrdinalIgnoreCase);
    }
    public bool WelcomeOpen => WelcomeLayer.Visibility == Visibility.Visible;
    public IReadOnlyList<RecoveredDraft> Recovered => project?.Recovered ?? [];
    public bool Modified { get; private set; }

    public void ShowWelcome()
    {
        if (openField is not null) Surface.Focus();
        canResume = project is not null;
        ResumeButton.Visibility = canResume ? Visibility.Visible : Visibility.Collapsed;
        var recent = settings.RecentProjects.Where(f => !string.IsNullOrWhiteSpace(f))
            .Select(f => new { Name = Path.GetFileName(f), Path = f }).ToArray();
        RecentList.ItemsSource = recent;
        EmptyRecent.Visibility = recent.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Workspace.Visibility = Visibility.Collapsed;
        WelcomeLayer.Visibility = Visibility.Visible;
        WelcomeLayer.ScrollToTop();
        Title = "Extron GUI Studio";
    }

    private void ResumeClick(object sender, RoutedEventArgs e)
    {
        WelcomeLayer.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        UpdateCaption();
        Surface.Focus();
    }

    private void FileMenuClick(object sender, RoutedEventArgs e)
    {
        var menu = Menu((FrameworkElement)sender);
        Item(menu, Loc.T("NewProject") + "…    Ctrl+N", ShowWelcome);
        Item(menu, Loc.T("Open") + "    Ctrl+O", () => OpenClick(sender, e));
        Item(menu, Loc.T("SaveProject") + "    Ctrl+S", () => SaveInteractive());
        Item(menu, Loc.T("SaveAs") + "    Ctrl+Shift+S", () => SaveInteractive(true));
        Item(menu, Loc.T("ResetBars") + "    Ctrl+Alt+0", ResetBars);
        menu.IsOpen = true;
    }

    private bool FileKey(Key key, ModifierKeys modifiers)
    {
        if (tool is not null) return false;
        if (modifiers == ModifierKeys.Control && key == Key.N) ShowWelcome();
        else if (modifiers == ModifierKeys.Control && key == Key.O) OpenClick(this, new());
        else if (!WelcomeOpen && key == Key.S && (modifiers == ModifierKeys.Control ||
            modifiers == (ModifierKeys.Control | ModifierKeys.Shift))) SaveInteractive(modifiers.HasFlag(ModifierKeys.Shift));
        else if (WelcomeOpen && canResume && key == Key.Escape) ResumeClick(this, new());
        else return false;
        return true;
    }

    private void RecentClick(object sender, RoutedEventArgs e) => TryOpen((string)((Button)sender).Tag);
    private void SampleClick(object sender, RoutedEventArgs e) => TryOpen(Path.Combine(Samples, (string)((Button)sender).Tag));
    private void OpenClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = Loc.T("Filter"), InitialDirectory = InitialFolder };
        if (dialog.ShowDialog(this) == true) TryOpen(dialog.FileName);
    }

    private string? InitialFolder => Path.GetDirectoryName(project is null || Sample(project.Path) ? settings.LastProject : project.Path);

    private string? ChooseTarget(string title)
    {
        var dialog = new SaveFileDialog
        {
            Title = Loc.T(title), InitialDirectory = InitialFolder, DefaultExt = ".studio.json",
            Filter = "Studio (*.studio.json)|*.studio.json", OverwritePrompt = false
        };
        while (dialog.ShowDialog(this) == true)
        {
            if (!File.Exists(dialog.FileName)) return dialog.FileName;
            MessageBox.Show(this, Loc.T("NewPath"), dialog.Title);
        }
        return null;
    }

    private void NewClick(object sender, RoutedEventArgs e)
    {
        if (ChooseTarget("NewProject") is not { } target) return;
        try { CreateProject(target, (string)((Button)sender).Tag); }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); }
    }

    public void CreateProject(string target, string profile)
    {
        if (!MayLeave()) return;
        var name = Path.GetFileNameWithoutExtension(target);
        if (name.EndsWith(".studio", StringComparison.OrdinalIgnoreCase)) name = name[..^7];
        Attach(ProjectFile.Create(target, StudioDocument.Create(profile, name)));
    }

    internal void TryOpen(string file)
    {
        try { Open(file); }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); }
    }

    private static bool FileError(Exception ex) => ex is InvalidDataException or InvalidOperationException
        or System.Text.Json.JsonException or IOException or UnauthorizedAccessException or ArgumentException
        or FormatException or OverflowException or NotSupportedException;

    private void Warn(string text) => MessageBox.Show(this, text, "Extron GUI Studio", MessageBoxButton.OK, MessageBoxImage.Warning);

    public void Open(string file)
    {
        if (MayLeave()) LoadProject(file);
    }

    private void LoadProject(string file)
    {
        var next = Sample(file)
            ? ProjectFile.OpenSample(file, Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Drafts"))
            : ProjectFile.Open(file);
        Attach(next);
        if (IsLoaded) OfferRecovery();
    }

    private void Attach(ProjectFile next)
    {
        var fresh = new EditorSession(next.Saved);
        EndTool(commit: false);
        handTool = spaceHand = linkTool = false;
        MoveTool.IsChecked = true;
        createKind = null;
        hover = hoverLink = null;
        fitted = true;
        SetSession(fresh);
        UseFile(next);
        WelcomeLayer.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        UpdateCaption();
        Fit();
        Refresh();
        if (IsLoaded) { PrepareInspectorLayouts(); Surface.Focus(); }
    }

    private void SetSession(EditorSession fresh)
    {
        if (session is not null) session.Changed -= SessionChanged;
        session = fresh;
        layerList = new(session);
        inspector = new(session);
        screenList = new(session, screenList?.PopupsOpen ?? true);
        session.Changed += SessionChanged;
    }

    private void UseFile(ProjectFile next)
    {
        draftTimer.Stop();
        if (project is not null)
        {
            try { if (Modified) project.DiscardDraft(); }
            catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); }
            project.Dispose();
        }
        project = next;
        path = next.Path;
        copyOnly = Sample(path);
        observed = session.Document;
        Modified = staleDraft = draftWarning = false;
        if (!copyOnly)
        {
            settings.LastProject = path;
            settings.RecentProjects = settings.RecentProjects.Prepend(path).Distinct(StringComparer.OrdinalIgnoreCase).Take(6).ToList();
            settings.Save();
        }
        UpdateCaption();
    }

    private void UpdateCaption()
    {
        if (!WelcomeOpen) Title = $"{(Modified ? "* " : "")}{Path.GetFileName(path)} — Extron GUI Studio";
    }

    private void TrackDocument()
    {
        if (project is null || ReferenceEquals(observed, session.Document)) return;
        observed = session.Document;
        Modified = project.IsModified(observed);
        UpdateCaption();
        // Bound the time to the next draft even during continuous edits.
        if (Modified) draftTimer.Start();
        else FlushDraft();
    }

    public void FlushDraft()
    {
        draftTimer.Stop();
        if (project is null) return;
        try
        {
            if (Modified) project.KeepDraft(session.Document, stale: staleDraft);
            else project.DiscardDraft();
            draftWarning = false;
        }
        catch (Exception ex) when (FileError(ex))
        {
            if (!draftWarning) Warn(Loc.Format("DraftError", ex.Message));
            draftWarning = true;
        }
    }

    private void OfferRecovery()
    {
        if (project is null) return;
        foreach (var draft in project.Recovered.ToArray())
        {
            var question = Loc.Format("RecoverFile", Path.GetFileName(path), draft.SavedAtUtc.ToLocalTime());
            if (draft.Stale) question += "\n\n" + Loc.T("StaleFile");
            var choice = MessageBox.Show(this, question, "Extron GUI Studio", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
            if (choice == MessageBoxResult.Cancel) return;
            try
            {
                if (choice == MessageBoxResult.Yes)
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
        if (Modified || project is null || !project.Recovered.Contains(draft)) throw new InvalidOperationException();
        var fresh = new EditorSession(draft.Document);
        project.KeepDraft(draft.Document, draft.Stale);
        SetSession(fresh);
        staleDraft = draft.Stale;
        copyOnly |= staleDraft;
        TrackDocument();
        Fit();
        Refresh();
        project.DiscardRecovered(draft);
    }

    public void SaveProject(string? target = null)
    {
        if (project is null || (target is null && copyOnly)) throw new InvalidOperationException(Loc.T("SaveAs"));
        if (target is not null) UseFile(ProjectFile.Create(target, session.Document));
        else
        {
            project.Save(session.Document);
            draftTimer.Stop();
            Modified = false;
            UpdateCaption();
        }
        UpdateStatus();
    }

    private bool SaveInteractive(bool saveAs = false)
    {
        if (openField is not null) Surface.Focus();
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
            return MessageBox.Show(this, Loc.T("SaveConflict"), "Extron GUI Studio", MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes && SaveInteractive(true);
        }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); return false; }
    }

    private bool MayLeave()
    {
        if (openField is not null) Surface.Focus();
        if (!Modified) return true;
        return MessageBox.Show(this, Loc.Format("SavePrompt", Path.GetFileName(path)), "Extron GUI Studio",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => SaveInteractive(),
            MessageBoxResult.No => true,
            _ => false
        };
    }

    private void ConfirmClose(object? sender, CancelEventArgs e)
    {
        if (IsLoaded && !MayLeave()) { e.Cancel = true; return; }
        if (Modified && project is not null)
        {
            try { project.DiscardDraft(); }
            catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); e.Cancel = true; }
        }
    }
}

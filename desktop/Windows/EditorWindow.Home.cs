using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Editor.Core;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

// The home page (05-074), as Figma's: a place beside the project tabs and not one of them. The button at the left of the
// top bar opens it, a tab leads back to its project. On the left the search, what is shown and the starred projects, on
// the right the files with their first page. In place of Figma's kinds of files it offers the touch panels.
public partial class EditorWindow
{
    private readonly Dictionary<string, HomeFile> homeFiles = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<HomeFile> found = [];  // the section's files or the search's, before the choices above them
    private string? homePanel;  // only this touch panel's projects; "" is a canvas of its own size, null is all

    public bool WelcomeOpen => WelcomeLayer.Visibility == Visibility.Visible;
    // Public for the tests
    public IReadOnlyList<HomeFile> FilesShown => HomeFiles.ItemsSource as IReadOnlyList<HomeFile> ?? [];
    public IReadOnlyList<HomeFile> StarredShown => StarredRows.ItemsSource as IReadOnlyList<HomeFile> ?? [];
    public Task HomeRead { get; private set; } = Task.CompletedTask;

    private void SetupHome()
    {
        HomeButton.Click += (_, _) => RunFromMenu(commands["StartScreen"]);
        HomePanels.ItemsSource = Edition.Presets.Select(panel => Outline(panel.Key, panel.Size, false, true,
            Loc.Format("NewFor", Edition.PresetName(panel.Key), Measure(panel.Size)))).ToList();
        LabelVersion();
        (HomeAsList.IsChecked, HomeAsGrid.IsChecked) = (settings.HomeList, !settings.HomeList);
        ShowHomeView();
        HomeSearch.TextChanged += (_, _) => ShowFiles();
        HomeSearch.PreviewKeyDown += (_, e) => { if (HomeKey(e.Key, Keyboard.Modifiers)) e.Handled = true; };
        HomeRecent.Checked += (_, _) => ChooseFiles();
        HomeExamples.Checked += (_, _) => ChooseFiles();
        HomeAsGrid.Checked += (_, _) => ChooseHomeView(false);
        HomeAsList.Checked += (_, _) => ChooseHomeView(true);
        HomePanelChoice.Click += (_, _) => HomePanelMenu().IsOpen = true;
        HomeSortChoice.Click += (_, _) => HomeSortMenu().IsOpen = true;
    }

    private static string Measure(CanvasSize size) => $"{size.Width} × {size.Height}";

    // The language changed
    private void LabelHome()
    {
        HomePanels.ItemsSource = Edition.Presets.Select(panel => Outline(panel.Key, panel.Size, false, true,
            Loc.Format("NewFor", Edition.PresetName(panel.Key), Measure(panel.Size)))).ToList();
        LabelVersion();
        foreach (var file in homeFiles.Values) file.Tell();
        if (WelcomeOpen) ShowFiles();
    }

    public void ShowWelcome()
    {
        fields.Finish();
        ShowPalette(false);
        bool fresh = !WelcomeOpen;
        Workspace.Visibility = Visibility.Collapsed;
        WelcomeLayer.Visibility = Visibility.Visible;
        Title = Edition.Name;
        if (fresh)
        {
            HomeSearch.Text = "";
            HomeScroll.ScrollToTop();
            HomeScroll.Focus();  // the keys go on: Page Down, Esc
        }
        ShowFiles();
        ShowTopBar();
    }

    private void CloseWelcome()
    {
        WelcomeLayer.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        UpdateCaption();
        Surface.Focus();
    }

    // Another section leaves the search
    private void ChooseFiles()
    {
        if (HomeSearch.Text == "") ShowFiles(); else HomeSearch.Text = "";
        HomeScroll.ScrollToTop();
    }

    private void ShowFiles()
    {
        string[] recent = [.. settings.RecentProjects.Where(file => !string.IsNullOrWhiteSpace(file))];
        string[] starred = [.. settings.StarredProjects.Where(file => !string.IsNullOrWhiteSpace(file))];
        bool searching = !string.IsNullOrWhiteSpace(HomeSearch.Text), examples = HomeExamples.IsChecked == true;
        // The first start has nothing to show but the examples
        bool empty = !searching && !examples && recent.Length == 0;
        IReadOnlyList<string> files = searching ? HomePage.Find(HomeSearch.Text, [.. recent, .. starred, .. SampleFiles]) : examples || empty ? SampleFiles : recent;
        HomeTitle.Text = Loc.T(searching ? "HomeResults" : examples ? "Samples" : "Recent");
        HomeHint.Visibility = HomeSearch.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        EmptyRecent.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        // The examples have their own order and stand together
        HomeChoices.Visibility = examples && !searching || empty ? Visibility.Collapsed : Visibility.Visible;
        found = [.. files.Select(FileOf)];
        ArrangeFiles();
        StarredRows.ItemsSource = starred.Select(FileOf).ToList();
        StarredPart.Visibility = starred.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        HomeRead = Task.WhenAll(found.Concat(StarredShown).Distinct().Select(ReadFile));
    }

    // Again after each file is read: its panel and its time are known only then
    private void ArrangeFiles()
    {
        bool choices = HomeChoices.Visibility == Visibility.Visible;
        var sort = Enum.Parse<HomeSort>(settings.HomeSort);
        var shown = choices ? HomePage.Arrange(found.Where(file => homePanel is null || !file.Known || file.Kind == homePanel), sort, file => file.Name, file => file.Written) : found;
        if (!shown.SequenceEqual(FilesShown)) HomeFiles.ItemsSource = shown;
        HomeNothing.Visibility = shown.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        (HomePanelText.Text, HomeSortText.Text) = (PanelChoice(homePanel), Loc.T("Sort" + sort));
        AutomationProperties.SetName(HomePanelChoice, Loc.Format("ChoicePanel", HomePanelText.Text));
        AutomationProperties.SetName(HomeSortChoice, Loc.Format("ChoiceSort", HomeSortText.Text));
    }

    private static string PanelChoice(string? panel) => panel is null ? Loc.T("AllPanels") : panel == "" ? Loc.T("OwnSize") : Edition.PresetName(panel);

    // Public for the tests
    public ContextMenu HomePanelMenu() => Choices(HomePanelChoice, [null, .. Edition.Presets.Select(preset => preset.Key), ""], PanelChoice, homePanel, panel => homePanel = panel);

    public ContextMenu HomeSortMenu() => Choices(HomeSortChoice, Enum.GetNames<HomeSort>(), sort => Loc.T("Sort" + sort), settings.HomeSort, sort =>
    {
        settings.HomeSort = sort!;
        settings.Save();
    });

    private ContextMenu Choices(FrameworkElement at, IEnumerable<string?> values, Func<string?, string> name, string? chosen, Action<string?> choose)
    {
        var menu = Menu(at);
        foreach (string? value in values)
        {
            Item(menu, name(value), () => { choose(value); ArrangeFiles(); HomeScroll.ScrollToTop(); });
            ((MenuItem)menu.Items[^1]!).IsChecked = value == chosen;
        }
        return menu;
    }

    private HomeFile FileOf(string path)
    {
        if (!homeFiles.TryGetValue(path, out var file)) homeFiles[path] = file = new(path, NameFrom(path), Sample(path));
        bool starred = settings.StarredProjects.Contains(path, StringComparer.OrdinalIgnoreCase);
        if (file.Starred != starred) file.Star(starred);
        return file;
    }

    private async Task ReadFile(HomeFile file)
    {
        var look = await Task.Run(() => HomeFile.Read(file.Path));
        // Said outright: a list asked for before the window's loop runs would come back on the reader's thread
        await Dispatcher.InvokeAsync(() =>
        {
            file.Show(look, TabOf(file.Path)?.Session.Document,
                document => Edition.PresetOf(document) is { } preset ? Edition.PresetName(preset) : Measure(document.Size));
            ArrangeFiles();
        });
    }

    private ProjectTab? TabOf(string path) => Projects.FirstOrDefault(open => string.Equals(open.File?.Path, path, StringComparison.OrdinalIgnoreCase));

    // Esc empties the search first, Enter opens the first file found. Public for the tests, which have no keyboard.
    public bool HomeKey(Key key, ModifierKeys modifiers)
    {
        if (modifiers != ModifierKeys.None || HomeSearch.Text == "") return false;
        if (key == Key.Escape) { HomeSearch.Text = ""; return true; }
        if (key != Key.Enter) return false;
        if (FilesShown.Count > 0) TryOpen(FilesShown[0].Path);
        return true;
    }

    private void ChooseHomeView(bool list)
    {
        if (settings.HomeList == list) return;
        settings.HomeList = list;
        settings.Save();
        ShowHomeView();
    }

    private void ShowHomeView()
    {
        string kind = settings.HomeList ? "Line" : "Card";
        HomeFiles.ItemsPanel = (ItemsPanelTemplate)FindResource($"Home{kind}s");
        HomeFiles.ItemTemplate = (DataTemplate)FindResource($"Home{kind}");
    }

    private static HomeFile FileUnder(object sender) => (HomeFile)((FrameworkElement)sender).DataContext;

    private void HomeFileClick(object sender, RoutedEventArgs e) => TryOpen(FileUnder(sender).Path);
    private void StarClick(object sender, RoutedEventArgs e) => StarFile(FileUnder(sender));
    private void OpenClick(object sender, RoutedEventArgs e) => OpenProject();

    // A project for the panel, as the plus makes one: no question, the file is chosen at the first save
    private void HomePanelClick(object sender, RoutedEventArgs e) => NewProject(((CanvasPreset)((FrameworkElement)sender).DataContext).Key);

    public void NewProject(string preset)
    {
        NewCanvas();
        TakePreset(preset);
    }

    private void StarFile(HomeFile file)
    {
        if (settings.StarredProjects.RemoveAll(path => string.Equals(path, file.Path, StringComparison.OrdinalIgnoreCase)) == 0) settings.StarredProjects.Add(file.Path);
        settings.Save();
        ShowFiles();
    }

    // The file itself stays
    private void ForgetFile(HomeFile file)
    {
        settings.RecentProjects.RemoveAll(path => string.Equals(path, file.Path, StringComparison.OrdinalIgnoreCase));
        settings.Save();
        ShowFiles();
    }

    // Beside the original, under a name asked at once: a copy is made to become another room's project
    private void CopyFile(HomeFile file)
    {
        if (AskName(file, "CopyTitle", ProjectFile.FreeName(file.Path, Loc.Format("CopyName", file.Name)), "CreateCopy", copy: true) is not { } target) return;
        // With the unsaved work, as its card shows it
        try { ProjectFile.Copy(file.Path, target, TabOf(file.Path) is { Modified: true } open ? open.Session.Document : null); }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); return; }
        settings.RecentProjects = HomePage.Remember(settings.RecentProjects, target);
        settings.Save();
        if (homePanel != file.Kind) homePanel = null;
        HomeRecent.IsChecked = true;
        HomeSearch.Text = "";
        ShowFiles();
        PointAt(target);
    }

    // The name of the file alone: the project inside, its numbers and its links stay
    private void RenameFile(HomeFile file)
    {
        if (AskName(file, "RenameTitle", file.Name, "RenameNow", copy: false) is not { } target || target == file.Path) return;
        try
        {
            if (TabOf(file.Path) is { File: { } held } open)
            {
                held.Rename(target);
                open.Rename();
            }
            else ProjectFile.Rename(file.Path, target);
        }
        catch (Exception ex) when (FileError(ex)) { Warn(ex.Message); return; }
        string Now(string path) => string.Equals(path, file.Path, StringComparison.OrdinalIgnoreCase) ? target : path;
        settings.RecentProjects = [.. settings.RecentProjects.Select(Now)];
        settings.StarredProjects = [.. settings.StarredProjects.Select(Now)];
        if (settings.LastProject is { } last) settings.LastProject = Now(last);
        settings.Save();
        homeFiles.Remove(file.Path);
        UpdateCaption();
        ShowFiles();
        PointAt(target);
    }

    // The path chosen, or null
    private string? AskName(HomeFile file, string title, string name, string action, bool copy) =>
        Dialog.AskText(this, Loc.Format(title, file.Name), Loc.T("ProjectName"), name, Loc.T(action), Loc.T("Cancel"), typed => ProjectFile.Problem(file.Path, typed, copy) switch
        {
            NameProblem.None => null,
            NameProblem.Empty => "",
            var problem => Loc.T("Name" + problem)
        }) is { } chosen ? ProjectFile.Beside(file.Path, chosen) : null;

    // The keyboard goes to the file, so it is seen wherever the order puts it
    private void PointAt(string path)
    {
        HomeFiles.UpdateLayout();
        if (FilesShown.FirstOrDefault(file => file.Path == path) is { } shown && HomeFiles.ItemContainerGenerator.ContainerFromItem(shown) is FrameworkElement at)
            at.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
    }

    private void HomeFileMenu(object sender, ContextMenuEventArgs e)
    {
        e.Handled = true;
        var menu = FileMenu(FileUnder(sender), (FrameworkElement)sender);
        if (e.CursorLeft >= 0) menu.Placement = PlacementMode.MousePoint;  // by a key it opens under the card
        menu.IsOpen = true;
    }

    // Public for the tests
    public ContextMenu FileMenu(HomeFile file, FrameworkElement at)
    {
        var menu = Menu(at);
        Item(menu, Loc.T("OpenFile"), () => TryOpen(file.Path));
        if (file.Sample) return menu;
        Item(menu, Loc.T("ShowInFolder"), () => ShowInFolder(file.Path), !file.Gone);
        Item(menu, Loc.T("CopyFile"), () => CopyFile(file), !file.Gone);
        Item(menu, Loc.T("RenameFile"), () => RenameFile(file), !file.Gone);
        Item(menu, file.StarTip, () => StarFile(file));
        if (settings.RecentProjects.Contains(file.Path, StringComparer.OrdinalIgnoreCase)) Item(menu, Loc.T("ForgetFile"), () => ForgetFile(file));
        return menu;
    }

    private void ShowInFolder(string file)
    {
        try { Process.Start("explorer.exe", $"/select,\"{file}\"")?.Dispose(); }
        catch (Win32Exception ex) { Warn(ex.Message); }
    }
}

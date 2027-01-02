using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Editor.Core.Model;
using Editor.Windows;

// 05-074: the home page, as Figma's: beside the tabs, with the recent and the starred projects
internal static partial class Program
{
    static void CheckHome(string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        (saved.RecentProjects, saved.StarredProjects, saved.HomeList, saved.LastProject) = ([], [], false, null);
        saved.Language = Loc.Instance.Language = "en";
        string place = Directory.CreateDirectory(Path.Combine(dir, "Hilton")).FullName;
        string sample = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json");
        string audio = Path.Combine(place, "Hall.studio.json"), small = Path.Combine(place, "Door.jilo"), broken = Path.Combine(place, "Broken.jilo"), gone = Path.Combine(place, "Gone.jilo");
        File.Copy(sample, audio);
        using (ProjectFile.Create(small, Document.Create("portrait", "Door"))) { }
        File.WriteAllText(broken, "{");
        File.SetLastWriteTime(audio, DateTime.Now.AddDays(-1));

        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false, Width = 1440 };
        window.Show();
        T Part<T>(string name) where T : class => (T)window.FindName(name);
        void Settle()
        {
            window.UpdateLayout();
            // The files are read away from the window's thread
            var frame = new DispatcherFrame();
            window.HomeRead.ContinueWith(_ => window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => frame.Continue = false));
            Dispatcher.PushFrame(frame);
            if (window.HomeRead.Exception is { } failed) throw failed;
            window.UpdateLayout();
        }
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }
        bool Seen(string name) => Part<UIElement>(name).IsVisible;
        string Shown() => string.Join(" ", window.FilesShown.Select(one => one.Name));
        // The buttons of a file: it and its star
        List<Button> Buttons(HomeFile file)
        {
            Settle();
            var found = new List<Button>();
            void Walk(DependencyObject at) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) { var child = VisualTreeHelper.GetChild(at, i); if (child is Button button) found.Add(button); Walk(child); } }
            Walk(Part<ItemsControl>("HomeFiles").ItemContainerGenerator.ContainerFromItem(file));
            return found;
        }
        void Choose(ContextMenu menu, string text) { menu.Items.Cast<MenuItem>().Single(item => (string)item.Header == text).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Settle(); }
        string Texts(ContextMenu menu) => string.Join(", ", menu.Items.Cast<MenuItem>().Select(item => item.Header));

        // The first start
        Settle();
        Check(window.WelcomeOpen && window.Projects.Count == 0 && Part<Button>("HomeButton").Tag is "on" && Seen("EmptyRecent") && Shown() == "Home Audio Restaurant Boardroom" && !Seen("StarredPart"),
            "home page: with no projects yet it says where they come from and shows the examples");
        Check(window.FilesShown.All(one => one is { Picture: not null, Gone: false, Note: "Landscape" }) && Buttons(window.FilesShown[0])[1].Visibility == Visibility.Collapsed && Texts(window.FileMenu(window.FilesShown[0], window)) == "Open",
            "home page: an example has its picture and panel, no star and no place in a folder");

        // A touch panel makes a project without a question, as the plus does
        var panels = Part<ItemsControl>("HomePanels");
        Check(string.Join(", ", panels.Items.Cast<CanvasPreset>().Select(one => one.Tip)) == "New project for Landscape, 1280 × 800, New project for Portrait, 320 × 480, New project for Full HD, 1920 × 1080, New project for Tablet, 1024 × 768", "home page: offers the canvas sizes");
        Click((Button)VisualTreeHelper.GetChild(panels.ItemContainerGenerator.ContainerFromIndex(1), 0));
        Check(!window.WelcomeOpen && window.Project is { File: null, Name: "Untitled" } && window.Session.Size.Width == 320 && window.ActiveTool == "Move", "home page: a click on a panel starts its project, the file is asked for at the first save");
        window.ShowWelcome();
        window.NewProject("landscape");
        Check(window.Projects.Count == 2 && window.Session.Size.Width == 1280, "home page: the next one gets a tab of its own");
        while (window.Projects.Count > 0)
        {
            if (window.Projects[0].Modified) Answer(() => window.CloseTab(window.Projects[0]), dialog => Press(dialog, "SecondaryButton"));
            else window.CloseTab(window.Projects[0]);
        }

        // The recent files
        foreach (var file in new[] { small, audio }) { window.Open(file); window.CloseTab(window.Project!); }
        saved.RecentProjects.AddRange([broken, gone]);
        window.ShowWelcome();
        Settle();
        HomeFile Of(string path) => window.FilesShown.Single(one => one.Path == path);
        Check(Shown() == "Hall Door Broken Gone" && !Seen("EmptyRecent") && Part<TextBlock>("HomeTitle").Text == "Recents", "home page: the recent projects, the last opened first");
        Check(Of(audio) is { Note: "Edited yesterday", Panel: "Landscape", Picture: BitmapSource { PixelWidth: 480, PixelHeight: 300 } } && Of(small) is { Note: "Edited just now", Picture: BitmapSource { PixelWidth: 213, PixelHeight: 320 } },
            "home page: each has its first page in the panel's shape and when it was edited");
        Check(Of(broken) is { Picture: null, Gone: false } && Of(gone) is { Picture: null, Gone: true, Note: "File not found" }, "home page: a damaged file and a missing one are told apart and stop nothing");
        Check(Directory.GetFiles(place, ".*").Length == 0, "home page: looking at the files leaves nothing beside them");
        var pixels = new byte[480 * 300 * 4];
        ((BitmapSource)Of(audio).Picture!).CopyPixels(pixels, 480 * 4, 0);
        int colours = pixels.Chunk(4).Select(p => (p[0], p[1], p[2])).Distinct().Count();
        Check(colours > 3, $"home page: the picture has the page's own controls ({colours} colours)");

        // The search: the only one here, the command search of the canvas waits (05-148)
        var search = Part<TextBox>("HomeSearch");
        double Room() => Part<FrameworkElement>("TopTabs").ActualWidth;
        double room = Room();
        search.Text = "door";
        Check(!Seen("FindButton") && window.CommandOf("FindCommand") is { Text: "Search projects", Keys: "Ctrl+K" } && window.EditKey(Key.K, ModifierKeys.Control) && !window.PaletteOpen &&
            FocusManager.GetFocusedElement(window) == search && search.SelectedText == "door", "home page: Ctrl+K leads to the search of projects, the one in the top bar is away");
        window.NewCanvas();
        Settle();
        Check(Seen("FindButton") && Room() == room && window.CommandOf("FindCommand").Text == "Find a command…" && window.EditKey(Key.K, ModifierKeys.Control) && window.PaletteOpen, "home page: over a project it is back, the tabs keep their place");
        window.ShowWelcome();
        window.CloseTab(window.Projects.Single());
        Settle();
        Check(!window.PaletteOpen && !Seen("FindButton") && window.FoundCommands.Count == 0 && search.Text == "", "home page: it closes the command search");
        search.Text = "hilton do";
        Check(Shown() == "Door" && Part<TextBlock>("HomeTitle").Text == "Search results" && !Seen("HomeHint"), "home page: the search finds by the name and the folder");
        search.Text = "audio";
        Check(Shown() == "Audio", "home page: and among the examples");
        search.Text = "nowhere";
        Check(Shown() == "" && Seen("HomeNothing") && window.HomeKey(Key.Enter, ModifierKeys.None) && window.WelcomeOpen, "home page: nothing found is said");
        Check(window.HomeKey(Key.Escape, ModifierKeys.None) && search.Text == "" && window.FilesShown.Count == 4 && !window.HomeKey(Key.Escape, ModifierKeys.None), "home page: Esc empties the search, the next one is the window's");
        search.Text = "door";
        Part<RadioButton>("HomeExamples").IsChecked = true;
        Check(search.Text == "" && Shown() == "Home Audio Restaurant Boardroom" && Part<TextBlock>("HomeTitle").Text == "Examples", "home page: another section leaves the search");
        Part<RadioButton>("HomeRecent").IsChecked = true;

        // The stars
        Click(Buttons(Of(small))[1]);
        Check(window.StarredShown.Single().Path == small && Of(small).Starred && Seen("StarredPart") && AppSettings.Load(AppSettings.DefaultPath).StarredProjects is [var kept] && kept == small, "home page: a starred project stands on the left and is kept");
        Check(Texts(window.FileMenu(Of(small), window)) == "Open, Show in folder, Make a copy…, Rename…, Remove from starred, Remove from recents" && !window.FileMenu(Of(gone), window).Items.Cast<MenuItem>().ElementAt(1).IsEnabled, "home page: a file's menu");
        // The menu key over a card, through WPF's own input: the event comes without a menu set on the element
        ContextMenu? opened = null;
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler((menu, _) => opened = (ContextMenu)menu));
        var card = Buttons(Of(small))[0];
        window.Activate();
        card.Focus();
        InputManager.Current.ProcessInput(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Apps) { RoutedEvent = Keyboard.KeyUpEvent });
        Settle();
        Check(card.IsKeyboardFocused || opened is not null, "home page: a card takes the keyboard");
        Check(opened is not null && Texts(opened).StartsWith("Open, Show in folder"), "home page: the menu key opens a file's menu");
        opened!.IsOpen = false;
        Choose(window.FileMenu(Of(small), window), "Remove from recents");
        Choose(window.FileMenu(Of(gone), window), "Remove from recents");
        Check(Shown() == "Hall Broken" && window.StarredShown.Count == 1 && File.Exists(small) && Texts(window.FileMenu(window.StarredShown[0], window)) == "Open, Show in folder, Make a copy…, Rename…, Remove from starred", "home page: a project taken off the recents keeps its star and its file");
        search.Text = "door";
        Check(Shown() == "Door", "home page: a starred project is found after it left the recents");
        Check(window.HomeKey(Key.Enter, ModifierKeys.None) && !window.WelcomeOpen && window.Project!.File!.Path == small, "home page: Enter opens the first one found");

        // What is open is shown as it is in its tab
        window.Open(audio);
        window.ShowWelcome();
        Settle();
        var before = Of(audio).Picture;
        window.ShowTab(window.Projects[1]);
        foreach (string key in window.Session.Screen(window.Session.StartPage!).Layers.Select(layer => layer.Key).ToList()) { window.Session.Select(key); window.Session.DeleteSelection(); }
        window.CommandOf("StartScreen").Run();
        Settle();
        ((BitmapSource)Of(audio).Picture!).CopyPixels(pixels, 480 * 4, 0);
        Check(before != Of(audio).Picture && pixels.Chunk(4).Select(p => (p[0], p[1], p[2])).Distinct().Count() == 1 && window.Projects[1].Modified, "home page: an open project is shown with its unsaved changes");
        Check(window.Title == "Jilo" && Shown().StartsWith("Hall Door"), "home page: opened again, a project is the first one");

        // The place: the page's side ends where the tabs begin
        double Left(string name) => Part<FrameworkElement>(name).TranslatePoint(new Point(), Part<FrameworkElement>("TopBar")).X;
        double tabs = Left("TopTabs");
        Check(Math.Abs(tabs - Part<FrameworkElement>("HomeSide").ActualWidth) < 0.5, "home page: its side ends where the tabs begin");
        window.ShowTab(window.Projects[0]);
        Settle();
        Check(Left("TopTabs") == tabs, "home page: the tabs stay in place when it opens and closes");
        window.ShowWelcome();
        window.Width = window.MinWidth;
        Settle();
        Check(Left("HomePanels") >= Left("HomeTitle") + Part<FrameworkElement>("HomeTitle").ActualWidth && Left("OpenButton") + Part<FrameworkElement>("OpenButton").ActualWidth <= window.ActualWidth && Left("HomeAsGrid") >= Left("HomeChoices") + Part<FrameworkElement>("HomeChoices").ActualWidth && Left("HomeAsList") + Part<FrameworkElement>("HomeAsList").ActualWidth <= window.ActualWidth, "home page: its head fits the narrowest window");
        Loc.Instance.Language = "ru";
        Settle();
        Check(Part<TextBlock>("HomeTitle").Text == "Недавние" && Of(audio).Note == "Изменён вчера" && Left("HomePanels") >= Left("HomeTitle") + Part<FrameworkElement>("HomeTitle").ActualWidth, "home page: Russian without a restart, the head fits too");
        Loc.Instance.Language = "en";

        // Cards or lines
        Part<RadioButton>("HomeAsList").IsChecked = true;
        Settle();
        Check(AppSettings.Load(AppSettings.DefaultPath).HomeList && Buttons(Of(audio)) is [{ ActualHeight: > 51 and < 53 }, _], "home page: the list has lines, and the choice is kept");
        Click(Buttons(Of(audio))[0]);
        Check(!window.WelcomeOpen && window.Project!.File!.Path == audio && window.Projects.Count == 2, "home page: a click shows the project already open");
        Answer(window.Close, dialog => Press(dialog, "SecondaryButton"));
        (saved.RecentProjects, saved.StarredProjects, saved.HomeList) = ([], [], false);
        saved.Save();
    }

}

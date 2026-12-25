using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-034: the top bar. One table of commands stands behind the menu under Studio's icon, the keys, the command search
// and the panels' list; the bar is the window's caption too.
internal static partial class Program
{
    static void CheckTopBar(string dir)
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.Toolbar = null;
        saved.DottedGrid = true;
        saved.Language = Loc.Instance.Language = "en";
        string file = Path.Combine(dir, "Top.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json"), file, true);
        saved.RecentProjects = [file];
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        // The canvas stayed black at start: the frames before the first showing are lost, so one has to follow it
        int frames = 0;
        window.ContentRendered += (_, _) => frames = 0;
        ((SkiaSurface)window.FindName("Surface")).Paint += _ => frames++;
        window.Show();
        window.UpdateLayout();
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Check(frames > 0, "canvas: drawn again once the window is shown");
        var w = window.Session;
        T Part<T>(string name) where T : class => (T)window.FindName(name);
        var menu = Part<MenuItem>("MainMenuItem");
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); window.UpdateLayout(); }
        void Choose(MenuItem item) { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); menu.IsSubmenuOpen = false; window.UpdateLayout(); }
        void Settle() => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        MenuItem Entry(params string[] ids)
        {
            menu.IsSubmenuOpen = false;
            menu.IsSubmenuOpen = true;
            Settle();
            return ids.Aggregate(menu, (at, id) => at.Items.OfType<MenuItem>().First(item => System.Windows.Automation.AutomationProperties.GetAutomationId(item) == id));
        }
        IEnumerable<string> Menus(CommandMenu at) => at.Entries().OfType<CommandMenu>().SelectMany(inner => Menus(inner).Prepend(inner.Id));

        // Settings name each language in itself, so it can be found from the other one
        window.CommandOf("SettingsCommand").Run();
        window.UpdateLayout();
        RadioButton english = Part<RadioButton>("LangEn"), russian = Part<RadioButton>("LangRu");
        Check(english is { Content: "English", IsChecked: true, IsVisible: true } && russian is { Content: "Русский", IsVisible: true },
            "settings: the languages are English and Русский");
        russian.IsChecked = true;
        bool switched = Loc.Instance.Language == "ru" && AppSettings.Load(AppSettings.DefaultPath).Language == "ru";
        english.IsChecked = true;
        Check(switched && Loc.Instance.Language == "en" && saved.Language == "en", "settings: a click on a language switches the window and is saved");
        window.ShowSettings(false);

        // The tools stand beside the icon, the project tabs in the middle, the search on the right
        double Left(string name) => Part<FrameworkElement>(name).TranslatePoint(new Point(), Part<FrameworkElement>("TopBar")).X;
        double Right(string name) => Left(name) + Part<FrameworkElement>(name).ActualWidth;
        bool Row(params string[] names) => names.Zip(names.Skip(1)).All(pair => Right(pair.First) <= Left(pair.Second) + 0.5);
        string[] row = ["TopMenu", "SaveButton", "UndoButton", "RedoButton", "PanelsButton", "SettingsButton", "TopTabs", "FindButton", "MinimizeButton"];
        Check(Row(row), "top bar: the tools on the left, the tabs in the middle, the search on the right");
        double wide = window.Width;
        window.Width = window.MinWidth;
        Settle();
        Check(Row(row) && Part<FrameworkElement>("TopTabs").ActualWidth > 300, "top bar: nothing overlaps in the narrowest window");
        window.Width = wide;
        Settle();
        var save = Part<Button>("SaveButton");
        object light = window.FindResource("Strong");
        double width = save.ActualWidth;
        bool quiet = save.IsEnabled && save.Style != light;
        window.CommandOf("NewPage").Run();
        window.UpdateLayout();
        Check(quiet && window.Modified && save.Style == light && Math.Abs(save.ActualWidth - width) < 0.5 && (string)save.ToolTip == "Save (Ctrl+S)", "top bar: Save is light once there is something to save, at the same width");
        Check(w.Undo() && !window.Modified && save.Style != light, "top bar: Save is quiet again after the step back");

        // The table
        var all = window.MainMenu.All().Select(item => item.Command).ToList();
        var keys = all.SelectMany(command => command.Shortcuts).ToList();
        Check(keys.Distinct().Count() == keys.Count && all.Select(command => command.Id).Distinct().Count() == all.Count, "commands: no two have the same key or name");
        Check(Menus(window.MainMenu).All(Loc.Complete) && all.All(command => Loc.Complete(command.Id) || command.Text != command.Id),
            "commands: every menu and command has its words");
        Check(!keys.Any(shortcut => shortcut.Modifiers == ModifierKeys.None && shortcut.Key is >= Key.A and <= Key.Z) &&
            new Shortcut(Key.OemPlus, ModifierKeys.Control).Matches(Key.Add, ModifierKeys.Control) && new Shortcut(Key.D0).Matches(Key.NumPad0, ModifierKeys.None),
            "commands: the letters stay with the tools, the number pad gives the same keys");

        // The menu behind the icon
        Entry();
        var top = menu.Items.Cast<object>().Select(item => item is MenuItem entry ? (string)entry.Header : "-");
        Check(string.Join(" ", top) == "Find a command… - Export GDL… - File Edit Screen Layer View Window - Settings… Help About Studio", "menu: its order, the search first, then Export, About last");
        Check(Entry("About") is { IsEnabled: true, HasItems: false } && Entry("HelpMenu").Items.Cast<object>().Last() is MenuItem { Header: "Report a problem…" },
            "menu: About opens at once and is not in Help too");
        Check(Entry("ExportCommand") is { IsEnabled: true, Icon: not null, InputGestureText: "Ctrl+Alt+E" }, "menu: Export with its picture and key, no menu to open first");
        w.Select(null);
        Check(!Entry("LayerMenu", "AlignMenu").IsEnabled && !Entry("EditMenu", "Undo").IsEnabled && !Entry("EditMenu", "DeleteAction").IsEnabled && Entry("LayerMenu", "AddMenu").IsEnabled,
            "menu: nothing selected, what needs a layer is dimmed");
        w.SelectMany(["title", "mute", "volume"]);
        var left = Entry("LayerMenu", "AlignMenu", "AlignLeft");
        Check(left.IsEnabled && left.InputGestureText == "Alt+A" && (string)left.Header == "Align left", "menu: a command shows its key");
        Choose(left);
        Check(w.RectOf("mute").X == 112 && w.RectOf("volume").X == 112 && w.CanUndo, "menu: a click runs the command");
        Check(Part<Button>("UndoButton").IsEnabled && !Part<Button>("RedoButton").IsEnabled && (string)Part<Button>("UndoButton").ToolTip == "Undo (Ctrl+Z)", "top bar: undo is on after an edit");
        Click(Part<Button>("UndoButton"));
        Check(!w.CanUndo && Part<Button>("RedoButton").IsEnabled && !Part<Button>("UndoButton").IsEnabled, "top bar: one click takes the whole step back");
        Click(Part<Button>("RedoButton"));
        Check(w.RectOf("mute").X == 112 && w.Undo(), "top bar: redo");
        Check((string)Entry("FileMenu", "RecentMenu").Items.Cast<MenuItem>().Single().Header == "Top.studio.json", "menu: the recent files");

        window.CommandOf("LogicCommand").Run();
        Check(Entry("ViewMenu", "LogicCommand").IsChecked && !Entry("ViewMenu", "DesignCommand").IsChecked && !Entry("LayerMenu").IsEnabled &&
            !Entry("ScreenMenu").IsEnabled && Entry("ExportCommand").IsEnabled, "menu: Logic has the same commands, layout is dimmed");
        window.CommandOf("DesignCommand").Run();
        menu.IsSubmenuOpen = false;

        void Press(Key key)
        {
            window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
            Settle();
        }
        Press(Key.F10);
        bool opened = window.MenuOpen;
        Press(Key.F10);
        Check(opened && !window.MenuOpen, "F10: opens the menu and closes it");

        // Keys that came with the menu
        ModifierKeys ctrl = ModifierKeys.Control;
        Check(window.EditKey(Key.D1, ctrl) && Math.Abs(window.View.Scale - 1) < 1e-9, "Ctrl+1: 100 %");
        Check(window.EditKey(Key.OemPlus, ctrl) && Math.Abs(window.View.Scale - 1.25) < 1e-9 && window.EditKey(Key.OemMinus, ctrl) && Math.Abs(window.View.Scale - 1) < 1e-9, "Ctrl+= and Ctrl+−: the zoom");
        Check(window.EditKey(Key.OemQuotes, ctrl) && !saved.DottedGrid && Part<ToggleButton>("StatusGrid").IsChecked == false && window.EditKey(Key.OemQuotes, ctrl) && saved.DottedGrid,
            "Ctrl+': the grid, the status bar follows");
        window.EditKey(Key.D0, ctrl);
        double fit = window.View.Scale;

        // Panels
        var arrange = Part<Card>("ArrangeBar");
        FrameworkElement leftPanel = Part<Card>("LeftPanel"), rightPanel = Part<Card>("RightPanel");
        var list = window.PanelsMenu();
        Check(string.Join(" ", list.Items.Cast<object>().Select(item => item is MenuItem entry ? $"{entry.Header}{(entry.IsChecked ? "+" : "")}" : "-")) ==
            "Pages and layers+ Control Panel+ Toolbar+ Inspector+ - Detach pages and layers Detach toolbar Detach inspector Panels in tabs - Canvas only Customize Control Panel… Customize toolbar… Customize inspector… Reset panels", "panels: the list says which are shown");
        window.CommandOf("ArrangeBar").Run();
        Check(!arrange.IsVisible && saved.Panels["ArrangeBar"].Hidden && AppSettings.Load(AppSettings.DefaultPath).Panels["ArrangeBar"].Hidden, "panels: the arrange panel is hidden and stays so after a restart");
        window.CommandOf("ArrangeBar").Run();
        window.UpdateLayout();
        Check(arrange.IsVisible && Math.Abs(arrange.TranslatePoint(new Point(), leftPanel).X - leftPanel.ActualWidth) < 1, "panels: it comes back to its place");
        Check(window.EditKey(Key.OemPipe, ctrl) && !leftPanel.IsVisible && !rightPanel.IsVisible && !arrange.IsVisible && Part<Card>("Bar").IsVisible && window.View.Scale > fit, "Ctrl+\\: the canvas alone, the fit takes the room");
        window.CommandOf("InspectorBar").Run();
        window.UpdateLayout();
        Check(rightPanel.IsVisible && leftPanel.IsVisible && window.CommandOf("InspectorBar").On!() && !window.CommandOf("CanvasOnly").On!(), "panels: a panel asked for brings the panels back");
        window.CommandOf("LayersBar").Run();
        Check(!window.CommandOf("LayersBar").On!(), "panels: the command folds a side panel");
        window.EditKey(Key.OemPipe, ctrl);
        Check(window.EditKey(Key.D0, ctrl | ModifierKeys.Alt) && leftPanel.IsVisible && window.CommandOf("LayersBar").On!() && Math.Abs(window.View.Scale - fit) < 0.001, "Ctrl+Alt+0: every panel is back");

        // The command search
        window.ShowPalette(true);
        window.SearchCommand("align left");
        var found = window.FoundCommands;
        Check(window.PaletteOpen && found.Count == 2 && found[0] is { Text: "Align left", Path: "Layer › Align", Keys: "Alt+A" } && found[1] is { Text: "To the left of the screen", Path: "Layer › Align to screen" }, "search: by words, with the place in the menu");
        window.PaletteKey(Key.Enter, ModifierKeys.None);
        Check(!window.PaletteOpen && w.RectOf("mute").X == 112 && w.Undo(), "search: Enter runs it");
        w.Select(null);
        window.ShowPalette(true);
        window.SearchCommand("align");
        window.PaletteKey(Key.Enter, ModifierKeys.None);
        Check(window.PaletteOpen && window.FoundCommands.All(item => !item.Can) && !w.CanUndo, "search: what cannot run now is dimmed and Enter does nothing");
        window.SearchCommand("qqq");
        Check(window.FoundCommands.Count == 0 && Part<TextBlock>("PaletteNothing").IsVisible && window.PaletteKey(Key.Escape, ModifierKeys.None) && !window.PaletteOpen, "search: nothing found, Esc closes");
        Loc.Instance.Language = "ru";
        window.ShowPalette(true);
        window.SearchCommand("левому");
        Check(window.FoundCommands[0] is { Text: "По левому краю", Path: "Слой › Выровнять" } && (string)Part<Button>("UndoButton").ToolTip == "Отменить (Ctrl+Z)", "search and buttons: Russian without a restart");
        window.ShowPalette(false);
        Loc.Instance.Language = "en";

        // Try, settings and the start screen
        window.CommandOf("TryCommand").Run();
        Check(w.Trying && !window.CommandOf("Undo").Can && !Part<Button>("PanelsButton").IsEnabled && window.CommandOf("TryCommand").Run() && !w.Trying, "Try: undo and panels wait");
        window.CommandOf("SettingsCommand").Run();
        Check(window.SettingsOpen && !Part<Menu>("TopMenu").IsEnabled && !Part<StackPanel>("TopTools").IsEnabled && !Part<Button>("FindButton").IsEnabled && Part<Button>("CloseButton").IsEnabled, "settings: the menu waits, the window's buttons do not");
        window.ShowSettings(false);
        window.CommandOf("StartScreen").Run();
        Check(!save.IsEnabled && Part<Button>("SettingsButton").IsEnabled, "start screen: settings open from the bar, there is nothing to save");
        Check(window.WelcomeOpen && window.TabsShown[^1] is { Current: true, Name: "Start screen" } && !window.CommandOf("SaveProject").Can && !window.EditKey(Key.D1, ModifierKeys.None) && window.CommandOf("Open").Can,
            "start screen: only opening and settings can run");
        window.Open(file);
        Check(!window.WelcomeOpen && window.Project is { Name: "Top", Current: true } top1 && top1.Tip == file, "top bar: the file's name");
        window.Session.Select("open-audio");
        window.Session.Nudge(1, 0);
        Check(window.Project!.Modified && window.Session.Undo() && !window.Project.Modified, "top bar: a dot while it is not saved");
        // Its own file: the example opened before asks where to put the copy
        window.Session.Nudge(3, 0);
        string before = File.ReadAllText(file);
        Click(save);
        Check(!window.Modified && save.Style != light && File.ReadAllText(file) != before && !window.Project!.Modified, "top bar: a click on Save writes the file");

        // The caption: what Windows is told is under the mouse
        window.UpdateLayout();
        nint handle = new WindowInteropHelper(window).Handle;
        nint Under(FrameworkElement part, double x)
        {
            var at = part.PointToScreen(new Point(x < 0 ? part.ActualWidth + x : x, part.ActualHeight / 2));
            return SendMessage(handle, 0x0084, 0, ((int)at.Y << 16) | ((int)at.X & 0xFFFF));
        }
        const int client = 1, caption = 2, maximize = 9;
        var bar = Part<FrameworkElement>("TopBar");
        var tabs = Part<FrameworkElement>("TopTabs");
        // On GitHub's 1024-pixel screen two tabs leave about 10 pixels beside the plus
        Check(Math.Abs(bar.ActualHeight - 36) < 0.5 && Under(tabs, -5) == caption && Under(tabs, 40) == client && Under(menu, 12) == client && Under(Part<Button>("FindButton"), 20) == client &&
            Under(Part<Button>("CloseButton"), 20) == client && Under(Part<Button>("MaximizeButton"), 20) == maximize, "caption: the free place moves the window, Windows knows the maximize button");
        window.WindowState = WindowState.Maximized;
        Settle();
        var work = WorkArea(window);
        var corner = bar.PointToScreen(new Point());
        var end = Part<FrameworkElement>("StatusLine");
        var bottom = end.PointToScreen(new Point(end.ActualWidth, end.ActualHeight));
        Check(Math.Abs(bottom.X - corner.X - work.Width) <= 2 && Math.Abs(bottom.Y - corner.Y - work.Height) <= 2, $"caption: a maximized window fills the screen and nothing is cut off ({bottom.X - corner.X:0}×{bottom.Y - corner.Y:0} of {work.Width:0}×{work.Height:0})");
        window.WindowState = WindowState.Normal;
        Settle();
        Check(Part<Grid>("TopRoot").Margin == default, "caption: at its own size the window has no margin");
        saved.RecentProjects = [];
        saved.Panels.Clear();
        window.Close();
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern nint SendMessage(nint window, int message, nint wide, nint @long);
}

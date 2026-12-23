using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Extron.Studio.Windows;

// A line of the command search: Path is where the command stands in the menu
public sealed record FoundCommand(Command Command, string Path)
{
    public string Text => Command.Text;
    public string Keys => Command.Keys;
    public bool Can { get; } = Command.Can;
}

// The top bar (05-034) in place of Windows' caption: Studio's icon with the whole menu behind it, as in Figma. Beside it
// saving, undo and redo, the panels and settings; the file in the middle; the command search and the window's buttons.
public partial class EditorWindow
{
    private const int Found = 8;

    private void SetupTopBar()
    {
        MainMenuItem.SubmenuOpened += (_, e) => { if (ReferenceEquals(e.OriginalSource, MainMenuItem)) FillMenu(MainMenuItem, mainMenu); };
        MainMenuItem.Items.Add(new MenuItem());  // so that it opens; the real ones come with the opening
        SaveButton.Click += (_, _) => RunFromMenu(commands["SaveProject"]);
        UndoButton.Click += (_, _) => RunFromMenu(commands["Undo"]);
        RedoButton.Click += (_, _) => RunFromMenu(commands["Redo"]);
        FindButton.Click += (_, _) => ShowPalette(true);
        PanelsButton.Click += (_, _) => PanelsMenu().IsOpen = true;
        PaletteText.TextChanged += (_, _) => ShowFound();
        PaletteList.PreviewMouseLeftButtonUp += (_, e) =>
        {
            if (ItemsControl.ContainerFromElement(PaletteList, (DependencyObject)e.OriginalSource) is ListBoxItem { Content: FoundCommand found }) RunFound(found);
        };
        MinimizeButton.Click += (_, _) => WindowState = WindowState.Minimized;
        MaximizeButton.Click += (_, _) => ToggleMaximized();
        CloseButton.Click += (_, _) => Close();
        SizeChanged += (_, _) => FindText.Visibility = SaveText.Visibility = ActualWidth < 760 ? Visibility.Collapsed : Visibility.Visible;
        TopBar.SizeChanged += (_, _) => FitTitle();
        TopTools.SizeChanged += (_, _) => FitTitle();
        FindButton.SizeChanged += (_, _) => FitTitle();
        StateChanged += (_, _) => ShowWindowState();
        SourceInitialized += (_, _) =>
        {
            var source = (HwndSource)PresentationSource.FromVisual(this)!;
            source.AddHook(CaptionMessage);
        };
        // The glass line of the WindowChrome costs the canvas the frames drawn before the window is first shown: it
        // stayed black until the mouse came over it
        ContentRendered += (_, _) => Surface.Invalidate();
        ScreenFit.KeepInside(this, TopRoot);
        LabelTopBar();
        ShowWindowState();
    }

    // The language changed
    private void LabelTopBar()
    {
        SaveButton.ToolTip = commands["SaveProject"].Label;
        UndoButton.ToolTip = commands["Undo"].Label;
        RedoButton.ToolTip = commands["Redo"].Label;
        FindButton.ToolTip = $"{Loc.T("FindButton")} ({commands["FindCommand"].Keys})";
        FindKeys.Text = commands["FindCommand"].Keys;
        ShowWindowState();
    }

    // What of it depends on the project: the history, the mode, the file
    private void ShowTopBar()
    {
        UndoButton.IsEnabled = commands["Undo"].Can;
        RedoButton.IsEnabled = commands["Redo"].Can;
        PanelsButton.IsEnabled = commands["LayersBar"].Can;
        SaveButton.IsEnabled = commands["SaveProject"].Can;
        SaveButton.Style = (Style)FindResource(Modified && !WelcomeOpen ? "Strong" : "Flat");
        FileTitle.Text = WelcomeOpen ? "Extron GUI Studio" : (Modified ? "● " : "") + System.IO.Path.GetFileName(path);
        FileTitle.ToolTip = WelcomeOpen ? null : path;
        UpdateControlBar();
    }

    // The middle is the window's, so the wider side leaves the same room on both
    private void FitTitle()
    {
        double left = TopTools.TranslatePoint(new Point(TopTools.ActualWidth, 0), TopBar).X, right = TopBar.ActualWidth - FindButton.TranslatePoint(new Point(), TopBar).X;
        FileTitle.MaxWidth = Math.Max(0, TopBar.ActualWidth - 2 * Math.Max(left, right) - 24);
    }

    // ---------- The menu ----------

    public bool MenuOpen => MainMenuItem.IsSubmenuOpen;

    // Filled at every opening: what can run now, the recent files and the language are then always right
    private void FillMenu(ItemsControl owner, CommandMenu menu)
    {
        owner.Items.Clear();
        foreach (var entry in menu.Entries())
            owner.Items.Add(entry switch
            {
                Command command => CommandItem(command),
                CommandMenu inner => SubMenu(inner),
                _ => new Separator { Style = (Style)FindResource("MenuLine") }
            });
    }

    private MenuItem SubMenu(CommandMenu menu)
    {
        var item = new MenuItem { Header = Loc.T(menu.Id), Style = (Style)FindResource("MenuEntry") };
        AutomationProperties.SetAutomationId(item, menu.Id);
        FillMenu(item, menu);
        item.IsEnabled = item.Items.OfType<MenuItem>().Any(inner => inner.IsEnabled);
        return item;
    }

    private MenuItem CommandItem(Command command)
    {
        var item = new MenuItem
        {
            Header = command.Text, InputGestureText = command.Keys, IsEnabled = command.Can, Style = (Style)FindResource("MenuEntry"),
            IsCheckable = command.On is not null, IsChecked = command.On?.Invoke() == true
        };
        if (command.Id is "FindCommand" or "ExportCommand") item.Icon = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = Glyph(command.Id == "FindCommand" ? "IconFind" : "IconExport") }
            .Themed(System.Windows.Shapes.Shape.StrokeProperty, "Dim");
        AutomationProperties.SetAutomationId(item, command.Id);
        item.Click += (_, _) => RunFromMenu(command);
        return item;
    }

    // F10 opens it. Alt does not: Alt+letters align layers, and Alt alone turns snapping off during a drag.
    private void OpenMenu()
    {
        MainMenuItem.Focus();
        MainMenuItem.IsSubmenuOpen = true;
        // At once: an arrow pressed right after F10 has to start from the first line
        (MainMenuItem.Items[0] as MenuItem)?.Focus();
    }

    private void CloseMenu()
    {
        MainMenuItem.IsSubmenuOpen = false;
        Surface.Focus();
    }

    // The same commands as in Window. Public for the tests.
    public ContextMenu PanelsMenu()
    {
        var menu = Menu(PanelsButton);
        (menu.FontFamily, menu.FontSize) = (FontFamily, FontSize);  // as the main menu's, not Windows' menu font
        FillMenu(menu, (CommandMenu)mainMenu.Entries().First(entry => entry is CommandMenu { Id: "WindowMenu" })!);
        return menu;
    }

    // ---------- The command search ----------

    public bool PaletteOpen => Palette.Visibility == Visibility.Visible;
    public IReadOnlyList<FoundCommand> FoundCommands => PaletteList.ItemsSource as IReadOnlyList<FoundCommand> ?? [];

    public void ShowPalette(bool show)
    {
        if (show == PaletteOpen) return;
        if (show) Surface.Focus();  // applies a field still being typed into
        Palette.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        PaletteText.Text = "";
        ShowFound();
        if (show) PaletteText.Focus(); else Surface.Focus();
    }

    // Every word typed has to be in the command's name or in its menu's. What can run now comes first.
    private void ShowFound()
    {
        if (!PaletteOpen) { PaletteList.ItemsSource = null; return; }
        var words = PaletteText.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        PaletteList.ItemsSource = mainMenu.All().Where(item => item.Command.Id != "FindCommand")
            .Where(item => words.All(word => $"{item.Path} {item.Command.Text}".Contains(word, StringComparison.CurrentCultureIgnoreCase)))
            .Select(item => new FoundCommand(item.Command, item.Path)).OrderByDescending(found => found.Can).Take(Found).ToList();
        PaletteList.SelectedIndex = 0;
        PaletteNothing.Visibility = PaletteList.HasItems ? Visibility.Collapsed : Visibility.Visible;
        PaletteHint.Visibility = PaletteText.Text == "" ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SearchCommand(string text) => PaletteText.Text = text;

    // Public for the tests, which have no keyboard. False: the key goes to the text.
    public bool PaletteKey(Key key, ModifierKeys modifiers)
    {
        if (key == Key.Escape || commands["FindCommand"].Shortcuts[0].Matches(key, modifiers)) { ShowPalette(false); return true; }
        if (modifiers != ModifierKeys.None) return false;
        switch (key)
        {
            case Key.Down or Key.Up when PaletteList.Items.Count > 0:
                PaletteList.SelectedIndex = Math.Clamp(PaletteList.SelectedIndex + (key == Key.Down ? 1 : -1), 0, PaletteList.Items.Count - 1);
                return true;
            case Key.Enter:
                if (PaletteList.SelectedItem is FoundCommand found) RunFound(found);
                return true;
            case Key.Tab: return true;
            default: return false;
        }
    }

    private void RunFound(FoundCommand found)
    {
        if (!found.Command.Can) return;
        ShowPalette(false);
        found.Command.Run();
    }

    private void PaletteBackdropDown(object sender, MouseButtonEventArgs e) => ShowPalette(false);

    // ---------- The window's buttons ----------

    private void ToggleMaximized() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void ShowWindowState()
    {
        bool maximized = WindowState == WindowState.Maximized;
        MaximizeButton.Content = maximized ? "\uE923" : "\uE922";
        MaximizeButton.ToolTip = Loc.T(maximized ? "RestoreWindow" : "Maximize");
        AutomationProperties.SetName(MaximizeButton, (string)MaximizeButton.ToolTip);
    }

    // Windows 11 shows its snap layouts over a button that says it is the maximize button. The mouse over such a button
    // is no longer WPF's, so its highlight and its click are made here.
    private nint CaptionMessage(nint window, int message, nint wide, nint @long, ref bool handled)
    {
        const int hitTest = 0x0084, move = 0x00A0, down = 0x00A1, up = 0x00A2, twice = 0x00A3, leave = 0x02A2, maximize = 9;
        switch (message)
        {
            case hitTest:
                bool over = OverMaximize(@long);
                if (!over) MaximizeButton.Tag = null;
                handled = over;
                return over ? maximize : 0;
            case move when wide == maximize:
                if (MaximizeButton.Tag is null) TrackLeave(window);
                MaximizeButton.Tag ??= "over";
                break;
            case leave:
                MaximizeButton.Tag = null;
                break;
            case down or twice when wide == maximize:
                MaximizeButton.Tag = "down";
                handled = true;
                break;
            case up when wide == maximize:
                handled = true;
                if (MaximizeButton.Tag is "down") ToggleMaximized();
                MaximizeButton.Tag = null;
                break;
        }
        return 0;
    }

    private bool OverMaximize(nint place)
    {
        if (!MaximizeButton.IsVisible) return false;
        var at = MaximizeButton.PointFromScreen(new Point((short)(place & 0xFFFF), (short)((place >> 16) & 0xFFFF)));
        return at.X >= 0 && at.Y >= 0 && at.X < MaximizeButton.ActualWidth && at.Y < MaximizeButton.ActualHeight;
    }

    private static void TrackLeave(nint window)
    {
        var track = new TrackMouse { Size = Marshal.SizeOf<TrackMouse>(), Flags = 0x12, Window = window };  // TME_LEAVE | TME_NONCLIENT
        TrackMouseEvent(ref track);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrackMouse { public int Size, Flags; public nint Window; public int Hover; }

    [DllImport("user32.dll")] private static extern bool TrackMouseEvent(ref TrackMouse track);
}

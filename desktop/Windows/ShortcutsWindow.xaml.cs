using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Extron.Studio.Windows;

// Every shortcut in one list (05-073), laid out as Excel for the web's: a search, a group, the user's own only, the table
// and the switch of the user's own keys. It reads the keys and never records one: that is Settings › Keys.
public partial class ShortcutsWindow : Window
{
    private const double Shadow = 40;  // the card's margin in XAML
    private readonly Func<IReadOnlyList<ShortcutRow>> read;
    private readonly Keymap keymap;
    private readonly Action<bool> useOwn;
    private IReadOnlyList<ShortcutRow> all = [];
    private bool reading;  // the switches are being set, not pressed
    private ContextMenu? menu;
    private string? group;  // null: every group

    // "Change…" was pressed: the caller opens Settings › Keys
    public bool Change { get; private set; }

    public ShortcutsWindow(Window owner, Func<IReadOnlyList<ShortcutRow>> read, Keymap keymap, Action<bool> useOwn)
    {
        (this.read, this.keymap, this.useOwn) = (read, keymap, useOwn);
        Resources = owner.Resources;  // the editor's buttons, icons, menus and scroll bar
        InitializeComponent();
        if (owner.IsLoaded) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        if (owner.ActualHeight > 0) Height = Math.Min(Height, owner.ActualHeight - 24 + 2 * Shadow);
        Search.TextChanged += (_, _) => Show();
        Clear.Click += (_, _) => { Search.Text = ""; Search.Focus(); };
        Groups.Click += (_, _) => GroupMenu().IsOpen = true;
        // Not Click: a screen reader's toggle raises none
        OwnOnly.Checked += (_, _) => Show();
        OwnOnly.Unchecked += (_, _) => Show();
        OwnSwitch.Checked += (_, _) => SwitchOwn(true);
        OwnSwitch.Unchecked += (_, _) => SwitchOwn(false);
        ChangeButton.Click += (_, _) => { Change = true; Close(); };
        CloseButton.Click += (_, _) => Close();
        PreviewKeyDown += (_, e) => e.Handled = ReadKey(e.Key == Key.System ? e.SystemKey : e.Key, Keyboard.Modifiers);
        Loaded += (_, _) => Appear();
        Read();
    }

    // Public for the tests
    public IReadOnlyList<ShortcutRow> Rows => List.ItemsSource as IReadOnlyList<ShortcutRow> ?? [];

    private void SwitchOwn(bool own)
    {
        if (reading) return;
        useOwn(own);
        Read();
    }

    private void Read()
    {
        reading = true;
        all = read();
        OwnSwitch.IsChecked = keymap.Own && keymap.HasOwn;
        OwnSwitch.IsEnabled = keymap.HasOwn;
        OwnOnly.IsEnabled = keymap.AnyChanged;
        if (!OwnOnly.IsEnabled) OwnOnly.IsChecked = false;
        OwnSwitch.ToolTip = keymap.HasOwn ? null : Loc.T("ShortcutsNoOwn");
        OwnOnly.ToolTip = keymap.AnyChanged ? null : Loc.T(keymap.HasOwn ? "ShortcutsOwnOff" : "ShortcutsNoOwn");
        reading = false;
        Show();
    }

    private new void Show()
    {
        var words = Search.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        List.ItemsSource = all.Where(row => (group is null || row.Group == group) && (OwnOnly.IsChecked != true || row.Changed) && row.Has(words)).ToList();
        GroupName.Text = group ?? Loc.T("ShortcutsAll");
        Nothing.Visibility = Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Hint.Visibility = Search.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        Clear.Visibility = Search.Text == "" ? Visibility.Collapsed : Visibility.Visible;
        Scroll.ScrollToTop();
    }

    public void ShowGroup(string? name)
    {
        group = name;
        Show();
    }

    // Public for the tests
    public ContextMenu GroupMenu()
    {
        menu = new ContextMenu { PlacementTarget = Groups, Placement = PlacementMode.Bottom, MinWidth = Groups.ActualWidth, Style = (Style)FindResource("ActionMenu"), FontFamily = FontFamily, FontSize = FontSize };
        foreach (string? name in all.Select(row => row.Group).Distinct().Prepend(null))
        {
            var item = new MenuItem { Header = name ?? Loc.T("ShortcutsAll"), IsChecked = name == group, Style = (Style)FindResource("ActionMenuItem") };
            if (item.IsChecked) item.Themed(ForegroundProperty, "AccentText");
            item.Click += (_, _) => ShowGroup(name);
            menu.Items.Add(item);
        }
        return menu;
    }

    // Esc and the window's own key close it; the arrows scroll while the search has the focus. Public for the tests.
    public bool ReadKey(Key key, ModifierKeys modifiers)
    {
        if (menu?.IsOpen == true) return false;  // the list of groups reads its own: Esc closes only it
        if (key == Key.Escape || keymap.Of("KeysCommand").Any(shortcut => shortcut.Matches(key, modifiers))) { Close(); return true; }
        if (modifiers != ModifierKeys.None || !Search.IsKeyboardFocused) return false;
        switch (key)
        {
            case Key.Down: Scroll.LineDown(); return true;
            case Key.Up: Scroll.LineUp(); return true;
            case Key.PageDown: Scroll.PageDown(); return true;
            case Key.PageUp: Scroll.PageUp(); return true;
            default: return false;
        }
    }

    private void Appear()
    {
        Search.Focus();
        if (!SystemParameters.ClientAreaAnimation) return;
        var time = TimeSpan.FromMilliseconds(180);
        var grow = new DoubleAnimation(0.97, 1, time) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        CardScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        CardScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, time));
    }

    private void CardDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}

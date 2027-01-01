using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Editor.Windows;

// 05-073: every shortcut in one window, and the switch of the user's own keys
internal static partial class Program
{
    static void CheckShortcuts(string dir)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, none = ModifierKeys.None;
        var settings = AppSettings.Current;
        settings.Keys.Clear();
        settings.OwnKeys = true;

        // The map: the chosen keys wait while they are off
        KeySlot one = new("one", () => "one", [new Shortcut(Key.D, ctrl)]), two = new("two", () => "two", [new Shortcut(Key.J, ctrl)]);
        var saved = new Dictionary<string, List<string>> { ["one"] = ["Ctrl+J"] };
        var map = new Keymap([one, two], saved, own: false);
        Check(map.Of("one").Single() == new Shortcut(Key.D, ctrl) && map.Of("two").Single() == new Shortcut(Key.J, ctrl) && !map.AnyChanged && map.HasOwn, "own keys off: the usual keys work");
        map.Own = true;
        Check(map.Of("one").Single() == new Shortcut(Key.J, ctrl) && map.Of("two").Count == 0 && saved.Count == 1, "own keys on: the chosen ones are back");

        string project = Path.Combine(dir, "Shortcuts.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"), project, true);
        var window = new EditorWindow(project) { ShowActivated = false, Left = -20000, Top = 0, Width = 1200, Height = 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Show();
        ShortcutsWindow? list = null;
        try
        {
            void Open()
            {
                list?.Close();
                list = window.ShortcutsWindow();
                list.ShowActivated = false;
                list.Show();
                list.UpdateLayout();
            }
            T Part<T>(string name) => (T)list!.FindName(name);
            void Click(string name)
            {
                // A toggle as a screen reader presses it: without a Click
                if (Part<ButtonBase>(name) is ToggleButton toggle) ((IToggleProvider)new ToggleButtonAutomationPeer(toggle)).Toggle();
                else Part<ButtonBase>(name).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            }
            ShortcutRow Row(string name) => list!.Rows.Single(row => row.Name == name);

            Open();
            var all = list!.Rows;
            var keyed = window.Keymap.Slots.Where(slot => window.Keymap.Of(slot.Id).Count > 0).ToList();
            Check(keyed.All(slot => all.Any(row => row.Text == string.Join(", ", window.Keymap.Of(slot.Id)))), "shortcuts: every key of the editor is listed");
            Check(all.Select(row => (row.Name, row.Group)).Distinct().Count() == all.Count && all.All(row => row.Name != "" && !row.Name.StartsWith("Fixed") && !row.Text.Contains('—') && !row.Changed),
                "shortcuts: each line once, with its name and its keys");
            Check(Row("Outline view").Parts.SequenceEqual([new("Ctrl", "+"), new("Y", "or"), new("Ctrl", "+"), new("Shift", "+"), new("O", "")]) && Row("Redo").Parts.SequenceEqual([new("Ctrl", "+"), new("Shift", "+"), new("Z", "")]), "shortcuts: two ways to do the same are told apart");
            Check(Row("Zoom in").Text == "Ctrl+=" && Row("Keyboard shortcuts").Text == "Ctrl+/" && Row("Deselect").Text == "Esc" && Row("Pull out a copy").Text == "Alt+drag" && Row("Select one layer inside a group") is { Text: "Ctrl+click", Group: "Layer" } && Row("Exit").Text == "Alt+F4",
                "shortcuts: signs, fixed keys and the mouse");
            Check(!Part<ToggleButton>("OwnSwitch").IsEnabled && !Part<ToggleButton>("OwnOnly").IsEnabled, "shortcuts: nothing of the user's own, nothing to switch");

            // Only the rows in view are built (05-124)
            var rows = Part<ItemsControl>("List");
            ContentPresenter? Shown(ShortcutRow row) => rows.ItemContainerGenerator.ContainerFromItem(row) as ContentPresenter;
            Settle(list);
            int built = all.Count(row => Shown(row) is not null);
            Check(built > 5 && built < all.Count && Shown(all[^1]) is null, $"shortcuts: the rows out of view are not built ({built} of {all.Count})");
            var scroll = Below<ScrollViewer>(rows).First();
            scroll.ScrollToBottom();
            Settle(list);
            Check(Shown(all[^1]) is { } end && end.TranslatePoint(new(0, end.ActualHeight), scroll).Y <= scroll.ActualHeight + 1, "shortcuts: the last row is reached");
            Part<TextBox>("Search").Text = "ctrl";
            Settle(list);
            Check(scroll.VerticalOffset == 0 && Shown(list.Rows[0]) is not null, "shortcuts: a search starts from the top");

            Part<TextBox>("Search").Text = "ctrl+d";
            Check(Row("Duplicate").Text == "Ctrl+D" && list.Rows.Count == 1 && Part<Button>("Clear").Visibility == Visibility.Visible, "shortcuts: found by the key");
            Part<TextBox>("Search").Text = "edit pull";
            Check(list.Rows.Single().Name == "Pull out a copy", "shortcuts: found by the group and the name");
            Part<TextBox>("Search").Text = "no such";
            Check(list.Rows.Count == 0 && Part<TextBlock>("Nothing").Visibility == Visibility.Visible, "shortcuts: nothing found is said");
            Click("Clear");
            Check(list.Rows.Count == all.Count, "shortcuts: the cross clears the search");

            var groups = list.GroupMenu().Items.Cast<MenuItem>().ToList();
            Check(string.Join(" ", groups.Select(item => item.Header)) == "All shortcuts Tools General File Edit Screen Layer View Window Help" && groups[0].IsChecked, "shortcuts: the groups are the menus");
            groups[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Check(list.Rows.Count > 0 && list.Rows.All(row => row.Group == "Tools") && Part<TextBlock>("GroupName").Text == "Tools" && list.Rows.Any(row => row.Text == "B"), "shortcuts: one group");

            // The user's own keys: seen, put aside and back
            window.OpenKeys();
            window.RecordFor(window.KeyRows.Single(row => row.Id == "DuplicateAction"));
            window.RecordKey(Key.J, ctrl);
            window.RecordFor(window.KeyRows.Single(row => row.Id == "Undo"));
            window.RecordKey(Key.Back, none);
            window.ShowSettings(false);
            Open();
            Check(Row("Duplicate") is { Changed: true, Text: "Ctrl+J" } && Row("Undo") is { Changed: true, Text: "—" } && Part<ToggleButton>("OwnSwitch") is { IsEnabled: true, IsChecked: true }, "shortcuts: own keys are marked, a removed one too");
            Click("OwnOnly");
            Check(list!.Rows.Select(row => row.Name).SequenceEqual(["Undo", "Duplicate"]), "shortcuts: only the user's own");
            Click("OwnSwitch");
            Check(Row("Duplicate") is { Changed: false, Text: "Ctrl+D" } && list.Rows.Count == all.Count && Part<ToggleButton>("OwnSwitch").IsEnabled && !Part<ToggleButton>("OwnOnly").IsEnabled &&
                window.CommandOf("DuplicateAction").Keys == "Ctrl+D" && window.CommandOf("Undo").Keys == "Ctrl+Z", "own keys off: the usual ones at once, in the window and in the editor");
            var kept = AppSettings.Load(AppSettings.DefaultPath);
            Check(!kept.OwnKeys && kept.Keys.Count == 2, "own keys off: kept for the next start, none is lost");
            Click("OwnSwitch");
            Check(Row("Duplicate").Text == "Ctrl+J" && window.CommandOf("DuplicateAction").Keys == "Ctrl+J" && settings.OwnKeys, "own keys on again");

            // Off, then a key is changed in Settings: they come back first, so a taken key is seen
            window.UseOwnKeys(false);
            window.OpenKeys();
            Check(window.KeysSaid == Loc.T("KeysOffTip") && ((Button)window.FindName("KeysReset")).IsEnabled, "Settings › Keys: says that the own keys are off");
            window.RecordFor(window.KeyRows.Single(row => row.Id == "SelectAll"));
            window.RecordKey(Key.J, ctrl);
            Check(settings.OwnKeys && window.KeysSaid.Contains("Ctrl+J") && window.CommandOf("DuplicateAction").Keys == "Ctrl+J" && window.CommandOf("SelectAll").Keys == "Ctrl+A", "Settings › Keys: a change turns the own keys on and asks about a taken one");
            window.UseOwnKeys(false);
            window.ResetKeys();
            Check(settings.OwnKeys && settings.Keys.Count == 0 && window.KeysSaid == Loc.T("KeysTip"), "Settings › Keys: Reset all leaves nothing switched off");
            window.ShowSettings(false);

            // Its keys and its place in the window
            Open();
            Check(!list!.ReadKey(Key.A, none) && list.ReadKey(Key.OemQuestion, ctrl) && !list.IsVisible, "shortcuts: Ctrl+/ closes it");
            Open();
            var menu = list.GroupMenu();
            menu.IsOpen = true;
            Check(!list.ReadKey(Key.Escape, none) && list.IsVisible, "shortcuts: Esc in the list of groups is the list's");
            menu.IsOpen = false;
            Check(list.ReadKey(Key.Escape, none) && !list.IsVisible, "shortcuts: Esc closes it");
            var status = (Button)window.FindName("StatusKeys");
            var bar = (Panel)status.Parent;
            Check(bar.Children.IndexOf(status) + 1 == bar.Children.IndexOf((UIElement)window.FindName("StatusGrid")) && (string)status.ToolTip == "Keyboard shortcuts (Ctrl+/)", "status bar: the button stands left of the grid");

            var root = (Grid)window.Content;
            int children = root.Children.Count;
            bool dimmed = false;
            void Answer(Action open)
            {
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
                {
                    list = PresentationSource.CurrentSources.OfType<PresentationSource>().Select(source => source.RootVisual).OfType<ShortcutsWindow>().Single();
                    dimmed = root.Children.Count == children + 1 && list.Owner == window;
                    Click("ChangeButton");
                });
                open();
            }
            Answer(() => status.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));
            Check(dimmed && root.Children.Count == children && window.SettingsOpen && ((RadioButton)window.FindName("KeysTab")).IsChecked == true, "shortcuts: Change… leads to Settings › Keys");
            window.ShowSettings(false);
            dimmed = false;
            Answer(() => window.EditKey(Key.OemQuestion, ctrl));
            Check(dimmed && window.SettingsOpen, "shortcuts: Ctrl+/ opens it over the dimmed editor");

            Loc.Instance.Language = "ru";
            Open();
            Check(Row("Рука, пока клавиша нажата").Text == "Пробел" && Row("Контурный вид").Parts[1].After == "или" && list.Title == "Сочетания клавиш", "shortcuts: in Russian");
        }
        finally
        {
            list?.Close();
            Loc.Instance.Language = "en";
            settings.Keys.Clear();
            settings.OwnKeys = true;
            settings.Save();
            window.Close();
        }
    }
}

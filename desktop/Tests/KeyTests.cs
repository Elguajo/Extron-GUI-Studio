using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Core.Editing;
using Editor.Windows;

// 05-067: the user's own keys, and what may not be taken
internal static partial class Program
{
    static IEnumerable<T> Below<T>(DependencyObject at) where T : DependencyObject => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
        .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => Below<T>(child).Prepend(child as T).OfType<T>());

    static void CheckKeys(string dir)
    {
        const ModifierKeys ctrl = ModifierKeys.Control, alt = ModifierKeys.Alt, shift = ModifierKeys.Shift, none = ModifierKeys.None;

        // How a key is written in settings.json
        var all = new[] { new Shortcut(Key.D0, ctrl | alt), new Shortcut(Key.OemPlus, ctrl), new Shortcut(Key.OemPipe, ctrl), new Shortcut(Key.F5), new Shortcut(Key.PageDown, alt | shift) };
        Check(all.All(one => Shortcut.Parse(one.Code) == one) && Shortcut.Parse("ctrl + g") == new Shortcut(Key.G, ctrl) && Shortcut.Parse("Ctrl+NumPad1") == new Shortcut(Key.D1, ctrl),
            "keys: written to the file and read back");
        Check(new[] { null, "", "+", "Ctrl+", "Ctrl", "5", "Ctrl+5", "-1", "Fn+A", "Ctrl+Nothing", "A,B" }.All(text => Shortcut.Parse(text) is null), "keys: what is not a key is not read");

        // The limits
        KeySlot Slot(string id, params Shortcut[] usual) => new(id, () => id, usual);
        var plain = Slot("plain", new Shortcut(Key.D, ctrl));
        var typing = Slot("typing", new Shortcut(Key.S, ctrl)) with { WhileTyping = true };
        var design = Slot("design", new Shortcut(Key.B)) with { Tool = true, Mode = EditorMode.Design };
        var logic = Slot("logic", new Shortcut(Key.L)) with { Tool = true, Mode = EditorMode.Logic };
        KeyAnswer Ask(KeySlot slot, Key key, ModifierKeys modifiers = none) => Keymap.Check(slot, new(key, modifiers));
        Check(new[] { (Key.Escape, none), (Key.Escape, ctrl), (Key.Enter, none), (Key.Space, ctrl), (Key.Tab, none), (Key.Tab, alt), (Key.Left, none), (Key.Up, shift), (Key.F4, alt), (Key.F10, none),
            (Key.Delete, ctrl | alt), (Key.G, ModifierKeys.Windows), (Key.LeftCtrl, ctrl) }.All(key => Ask(plain, key.Item1, key.Item2) == KeyAnswer.Reserved), "keys: Esc, Enter, Space, Tab, the arrows, F10 and Windows' own are never given away");
        Check(Ask(plain, Key.G) == KeyAnswer.Fine && Ask(plain, Key.Left, ctrl) == KeyAnswer.Fine && Ask(typing, Key.G) == KeyAnswer.NeedsModifier && Ask(typing, Key.G, shift) == KeyAnswer.NeedsModifier &&
            Ask(typing, Key.F5) == KeyAnswer.Fine && Ask(typing, Key.C, ctrl) == KeyAnswer.Typing && Ask(typing, Key.Left, ctrl | shift) == KeyAnswer.Typing && Ask(typing, Key.G, ctrl) == KeyAnswer.Fine,
            "keys: a command that works while typing leaves the text its keys");
        Check(Ask(design, Key.G) == KeyAnswer.Fine && Ask(design, Key.G, ctrl) == KeyAnswer.NeedsLetter && Ask(design, Key.F5) == KeyAnswer.NeedsLetter, "keys: a tool takes a letter");

        // The map
        var saved = new Dictionary<string, List<string>>();
        var map = new Keymap([plain, typing, design, logic], saved);
        Check(!map.AnyChanged && map.Owner("typing", new(Key.D, ctrl))?.Id == "plain" && map.Owner("logic", new(Key.B)) is null && map.Owner("plain", new(Key.L))?.Id == "logic",
            "keys: tools of different modes may share a letter, a command may not");
        map.Set("typing", new(Key.D, ctrl));
        Check(map.Of("typing").Single() == new Shortcut(Key.D, ctrl) && map.Of("plain").Count == 0 && saved.Keys.SequenceEqual(["typing"]), "keys: a taken key leaves its command, only the choice is saved");
        Check(map.Reset("plain")?.Id == "typing" && map.Of("plain").Count == 0, "keys: a usual key in use elsewhere is not taken back in silence");
        Check(map.Reset("typing") is null && map.Of("plain").Single() == new Shortcut(Key.D, ctrl) && !map.AnyChanged && saved.Count == 0, "keys: a reset returns both");
        map.Clear("plain");
        Check(new Keymap(map.Slots, saved).Of("plain").Count == 0 && map.Changed("plain"), "keys: no key is a choice too");
        map.Set("plain", new(Key.D, ctrl));
        Check(saved.Count == 0, "keys: the usual key chosen by hand is not a change");
        bool refused = false;
        try { map.Set("plain", new(Key.Escape)); } catch (ArgumentException) { refused = true; }
        Check(refused && !map.AnyChanged, "keys: a reserved key cannot be set");
        var broken = new Dictionary<string, List<string>> { ["plain"] = ["Escape", "nonsense"], ["typing"] = ["Ctrl+G", "C"], ["design"] = ["G"], ["logic"] = null!, ["future"] = ["Ctrl+J"] };
        map = new(map.Slots, broken);
        Check(map.Of("plain").Single() == new Shortcut(Key.D, ctrl) && map.Of("typing").Single() == new Shortcut(Key.G, ctrl) && map.Of("design").Single() == new Shortcut(Key.G) &&
            map.Of("logic").Single() == new Shortcut(Key.L), "keys: a broken line of the file leaves the usual key");
        map.Set("plain", new(Key.H, ctrl));
        Check(broken["future"].Single() == "Ctrl+J", "keys: a command this version does not know keeps its key in the file");
        map = new(map.Slots, new() { ["plain"] = ["Ctrl+G"], ["typing"] = ["Ctrl+G"] });
        Check(map.Of("plain").Single() == new Shortcut(Key.G, ctrl) && map.Of("typing").Single() == new Shortcut(Key.S, ctrl), "keys: the file cannot give one key to two commands");

        // The window
        var settings = AppSettings.Current;
        settings.Keys.Clear();
        string project = Path.Combine(dir, "Keys.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"), project, true);
        var window = new EditorWindow(project) { ShowActivated = false, Left = -20000, Top = 0, Width = 1200, Height = 800, WindowStartupLocation = WindowStartupLocation.Manual };
        window.Show();
        try
        {
            T Part<T>(string name) => (T)window.FindName(name);
            KeyRow Row(string id) => window.KeyRows.Single(row => row.Id == id);
            void Record(string id, Key key, ModifierKeys modifiers = none) { window.RecordFor(Row(id)); window.RecordKey(key, modifiers); }
            var w = window.Session;
            Check(window.Keymap.Slots.All(slot => slot.Usual.All(shortcut => Keymap.Check(slot, shortcut) == KeyAnswer.Fine && window.Keymap.Owner(slot.Id, shortcut) is null)),
                "keys: every usual key keeps the limits");
            Check(window.Keymap.Slots.All(slot => Loc.Complete(slot.Id) || slot.Name() is { Length: > 0 } name && name != slot.Id && !name.StartsWith("Kind.")), "keys: every command and tool has its name");

            window.OpenKeys();
            window.UpdateLayout();
            Check(window.SettingsOpen && Part<RadioButton>("KeysTab").IsChecked == true && window.KeyRows.Count == window.Keymap.Slots.Count && !Part<Button>("KeysReset").IsEnabled,
                "Settings › Keys: it has every command and tool");
            // Only the rows in view are built, or Settings would open a quarter of a second later (05-124)
            var list = Part<ItemsControl>("KeysList");
            Button Plate(string id) => Below<Button>(list).Single(button => AutomationProperties.GetAutomationId(button) == id);
            Settle(window);
            int built = window.KeyRows.Count(row => list.ItemContainerGenerator.ContainerFromItem(row) is not null);
            Check(built > 5 && built < window.KeyRows.Count, "Settings › Keys: the rows out of view are not built");
            var scroll = Below<ScrollViewer>(list).First();
            Check(Math.Abs(scroll.ExtentHeight / (32 * window.KeyRows.Count) - 1) < 0.03 && scroll.ScrollableHeight > 0, $"Settings › Keys: the scroll bar knows every row ({scroll.ExtentHeight:0} for {window.KeyRows.Count})");
            // Another program's window may take the keyboard while the rows are laid out (05-132): then the step is made again
            bool taken = false;
            window.Deactivated += (_, _) => taken = true;
            bool Kept(Action<Button> step)
            {
                for (int i = 0; i < 5; i++)
                {
                    window.Activate();
                    window.RecordFor(null);
                    scroll.ScrollToTop();
                    Settle(window);
                    var first = Plate(window.KeyRows[0].Id);
                    taken = false;
                    Keyboard.Focus(first);
                    if (!first.IsKeyboardFocused) continue;
                    step(first);
                    if (!taken) return true;
                }
                return false;
            }
            bool waits = false;
            if (Kept(first =>
                {
                    window.RecordFor(window.KeyRows[0]);
                    scroll.ScrollToBottom();
                    Settle(window);
                    waits = window.KeyRows[0].Recording && first.IsKeyboardFocused;
                }))
                Check(waits, "Settings › Keys: scrolled away, the row still waits for its key");
            else Console.WriteLine("SKIP Settings › Keys: scrolled away, another window took the keyboard");
            window.RecordFor(null);
            // As a held Tab sends it: the next one comes as soon as the rows are laid out, before the editor is idle
            FocusNavigationDirection[] ways = [FocusNavigationDirection.Next, FocusNavigationDirection.Previous];
            var reached = new int[ways.Length];
            if (Kept(_ =>
                {
                    for (int way = 0; way < ways.Length; way++)
                    {
                        var seen = new HashSet<string>();
                        for (int i = 0; i < 2 * window.KeyRows.Count && Keyboard.FocusedElement is Button { DataContext: KeyRow row } at; i++)
                        {
                            seen.Add(row.Id);
                            if (seen.Count == window.KeyRows.Count) break;
                            at.MoveFocus(new TraversalRequest(ways[way]));
                            window.Dispatcher.Invoke(() => { }, DispatcherPriority.Input);
                        }
                        reached[way] = seen.Count;
                    }
                }))
                for (int way = 0; way < ways.Length; way++)
                    Check(reached[way] == window.KeyRows.Count, $"Settings › Keys: a held Tab goes through every row, {ways[way]} ({reached[way]})");
            else Console.WriteLine("SKIP Settings › Keys: a held Tab, another window took the keyboard");
            scroll.ScrollToBottom();
            Settle(window);
            Check(Plate(window.KeyRows[^1].Id).IsVisible, "Settings › Keys: the last row is reached");

            Part<TextBox>("KeysSearch").Text = "layer dupl";
            Check(window.KeyRows.Count == 0, "Settings › Keys: every word has to be there");
            Part<TextBox>("KeysSearch").Text = "ctrl+d";
            Check(window.KeyRows.Single() is { Id: "DuplicateAction", Keys: "Ctrl+D", Changed: false }, "Settings › Keys: a command is found by its key");
            Part<TextBox>("KeysSearch").Text = "";

            window.RecordFor(Row("DuplicateAction"));
            Check(Row("DuplicateAction") is { Recording: true } && window.RecordKey(Key.LeftCtrl, ctrl) && Row("DuplicateAction").Recording && window.RecordKey(Key.J, ctrl) &&
                Row("DuplicateAction") is { Recording: false, Keys: "Ctrl+J", Changed: true } && Part<Button>("KeysReset").IsEnabled, "Settings › Keys: the pressed key is the new one");
            Record("DuplicateAction", Key.Escape);
            Check(Row("DuplicateAction") is { Recording: false, Keys: "Ctrl+J" } && window.SettingsOpen && !window.RecordKey(Key.Escape, none), "Settings › Keys: Esc leaves the key, the next one is the window's");
            Record("DuplicateAction", Key.F4, alt);
            Check(Row("DuplicateAction").Recording && window.KeysSaid == Loc.Format("KeysReserved", "Alt+F4"), "Settings › Keys: a refused key says why and waits for another");
            Record("DuplicateAction", Key.S, ctrl);
            Check(window.KeysSaid.Contains("Ctrl+S") && Part<Button>("KeysReplace").Visibility == Visibility.Visible && window.CommandOf("SaveProject").Keys == "Ctrl+S" && window.CommandOf("DuplicateAction").Keys == "Ctrl+J",
                "Settings › Keys: a taken key asks first");
            Check(window.RecordKey(Key.Escape, none) && Part<Button>("KeysReplace").Visibility != Visibility.Visible, "Settings › Keys: Esc answers no");
            Record("DuplicateAction", Key.S, ctrl);
            window.ReplaceKey();
            Check(window.CommandOf("DuplicateAction").Keys == "Ctrl+S" && window.CommandOf("SaveProject").Keys == "" && window.CommandOf("SaveProject").Label == Loc.T("SaveProject"),
                "Settings › Keys: Replace moves the key, the tooltip follows");
            window.ResetKey("DuplicateAction");
            Check(window.CommandOf("DuplicateAction").Keys == "Ctrl+D" && window.CommandOf("SaveProject").Keys == "Ctrl+S", "Settings › Keys: one reset returns both keys");
            Record("Undo", Key.Back);
            Check(window.CommandOf("Undo").Keys == "" && Row("Undo").Keys == "—" && (string)Part<Button>("UndoButton").ToolTip == Loc.T("Undo"), "Settings › Keys: Backspace leaves no key");
            window.ResetKey("Undo");

            Record("DuplicateAction", Key.J, ctrl);
            Record("Tool.button", Key.G);
            Record("SettingsCommand", Key.F2);
            Record("FindCommand", Key.Back);
            window.ShowSettings(false);
            w.SetMode(EditorMode.Design);
            w.SelectAll();
            string Text() => w.Document.Serialize();
            string before = Text();
            Check(!window.EditKey(Key.D, ctrl) && Text() == before && window.EditKey(Key.J, ctrl) && Text() != before && w.Undo() && Text() == before, "own keys: the new one works, the old one does not");
            Check(!window.ToolKey(Key.B, down: true) && window.ToolKey(Key.G, down: true) && window.ActiveTool == "button" && ((string)Part<RadioButton>("ButtonTool").ToolTip).StartsWith("Button (G) —") && Tip.GetParts(Part<RadioButton>("ButtonTool")) is { Name: "Button", Keys: "G" } &&
                window.CommandOf("AddButton").Keys == "G", "own keys: a tool's letter, its tooltip and its menu line");
            Check(window.EditKey(Key.F2, none) && window.SettingsOpen, "own keys: Settings opens by its new key");
            window.ShowSettings(false);
            window.ShowPalette(true);
            Check(window.PaletteOpen && !window.PaletteKey(Key.K, ctrl) && window.PaletteKey(Key.Escape, none), "own keys: the command search works without a key");

            var again = AppSettings.Load(AppSettings.DefaultPath);
            Check(again.Keys.Count == 4 && again.Keys["DuplicateAction"].Single() == "Ctrl+J" && again.Keys["Tool.button"].Single() == "G" && again.Keys["FindCommand"].Count == 0, "own keys: kept for the next start");
            Loc.Instance.Language = "ru";
            Check((string)Part<RadioButton>("ButtonTool").ToolTip == "Кнопка (G) — щелчок или протяжка на холсте", "own keys: the other language shows them too");
            Loc.Instance.Language = "en";
            window.ResetKeys();
            Check(settings.Keys.Count == 0 && !window.Keymap.AnyChanged && window.CommandOf("FindCommand").Keys == "Ctrl+K" && window.CommandOf("AddButton").Keys == "B", "own keys: Reset all");
            Check((!window.EditKey(Key.F2, none) || !window.SettingsOpen) && window.EditKey(Key.OemComma, ctrl) && window.SettingsOpen, "own keys: Ctrl+, opens Settings again");
        }
        finally
        {
            Loc.Instance.Language = "en";
            settings.Keys.Clear();
            settings.Save();
            while (window.Session.Undo()) { }
            window.Close();
        }
    }
}

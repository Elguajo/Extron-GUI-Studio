using System.ComponentModel;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using Editor.Canvas;

namespace Editor.Windows;

// A line of Settings › Keys
public sealed class KeyRow(string id, string name, string path) : INotifyPropertyChanged
{
    private (string Keys, bool Changed, bool Recording) shown = ("", false, false);

    public string Id => id;
    public string Name => name;
    public string Path => path;
    public string Keys => shown.Recording ? Loc.T("KeysPress") : shown.Keys == "" ? "—" : shown.Keys;
    public bool Changed => shown.Changed;
    public bool Recording => shown.Recording;
    public string Spoken => $"{name}, {path}: {Keys}";
    public override string ToString() => Spoken;  // the list of keys asks for it

    public void Show(string keys, bool changed, bool recording)
    {
        if (shown == (keys, changed, recording)) return;
        shown = (keys, changed, recording);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

// The user's own keys (05-067): Settings › Keys lists every command and tool, a press on a key records another one.
// What may not be taken is in Keymap; the menus, tooltips and the command search show what was chosen.
public partial class EditorWindow
{
    private Keymap keymap = null!;
    private KeyRow? recording;
    private (KeyRow Row, Shortcut Shortcut)? clash;  // that key has an owner: the note asks

    private static string ToolSlot(string tool) => "Tool." + tool;

    private void SetupKeys()
    {
        var tools = ToolCatalog.All.Select(tool => new KeySlot(ToolSlot(tool.Name), () => Loc.T("Kind." + tool.Name), [new Shortcut(Enum.Parse<Key>(tool.Shortcut.ToString()))]) { Tool = true, Mode = tool.Mode });
        // Layer › Add chooses the same tools and shows their letters
        var own = commands.Values.Where(command => ToolOf(command) is null)
            .Select(command => new KeySlot(command.Id, command.Name, command.Shortcuts) { WhileTyping = command.WhileTyping });
        keymap = new([.. tools, .. own], settings.Keys, settings.OwnKeys);
        TakeKeys();
        KeysSearch.TextChanged += (_, _) => ShowKeys();
        KeysReplace.Click += (_, _) => ReplaceKey();
        KeysReset.Click += (_, _) =>
        {
            if (Dialog.Ask(this, Loc.T("KeysTab"), Loc.T("KeysResetAsk"), Loc.T("KeysReset"), cancel: Loc.T("Cancel")) == DialogChoice.Primary) ResetKeys();
        };
    }

    private static CanvasToolInfo? ToolOf(Command command) => ToolCatalog.All.FirstOrDefault(tool => "Add" + tool.Title == command.Id);

    private void TakeKeys()
    {
        foreach (var command in commands.Values)
            if (ToolOf(command) is { } tool) command.OtherKey = ToolLetter(tool); else command.Shortcuts = keymap.Of(command.Id);
    }

    private string? ToolLetter(CanvasToolInfo tool) => keymap.Of(ToolSlot(tool.Name)) is [var first, ..] ? first.ToString() : null;

    private CanvasToolInfo? ToolFor(Key key) => ToolCatalog.All.FirstOrDefault(tool => tool.In(session.Mode) && keymap.Of(ToolSlot(tool.Name)).Any(shortcut => shortcut.Matches(key, ModifierKeys.None)));

    // Public for the tests, which have no keyboard
    public Keymap Keymap => keymap;
    public IReadOnlyList<KeyRow> KeyRows => KeysList.ItemsSource as IReadOnlyList<KeyRow> ?? [];
    public string KeysSaid => KeysNote.Text;

    public void OpenKeys()
    {
        KeysTab.IsChecked = true;
        OpenSettings();
        KeysSearch.Focus();
    }

    // Every word typed has to be in the name, the menu's name or the keys, as in the command search
    private void ShowKeys()
    {
        StopKeys();
        if (KeysPane.Visibility != Visibility.Visible) { KeysList.ItemsSource = null; return; }
        var paths = mainMenu.All().Where(item => commands.ContainsKey(item.Command.Id)).ToDictionary(item => item.Command.Id, item => item.Path);
        var words = KeysSearch.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        KeysList.ItemsSource = keymap.Slots.Select(slot => new KeyRow(slot.Id, slot.Name(), slot.Tool ? Loc.T("ToolsName") : paths[slot.Id]))
            .Where(row => words.All(word => $"{row.Name} {row.Path} {KeysOf(row.Id)}".Contains(word, StringComparison.CurrentCultureIgnoreCase))).ToList();
        KeysNothing.Visibility = KeyRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        KeysHint.Visibility = KeysSearch.Text == "" ? Visibility.Visible : Visibility.Collapsed;
        ShowKeyRows();
    }

    // Exit and Deselect have a key of their own that stays
    private string KeysOf(string id) => keymap.Of(id) is { Count: > 0 } keys ? string.Join(", ", keys) : commands.GetValueOrDefault(id)?.OtherKey ?? "";

    private void ShowKeyRows()
    {
        foreach (var row in KeyRows) row.Show(KeysOf(row.Id), keymap.Changed(row.Id), row == recording);
        KeysReset.IsEnabled = keymap.HasOwn;
    }

    private void SayKeys(string text, bool replace = false, bool problem = false)
    {
        KeysNote.Text = text;
        KeysNote.Themed(ForegroundProperty, problem ? "Caution" : "Faint");
        KeysReplace.Visibility = replace ? Visibility.Visible : Visibility.Collapsed;
        UIElementAutomationPeer.FromElement(KeysNote)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    // Nothing is being recorded or asked any more
    private void StopKeys()
    {
        (recording, clash) = (null, null);
        SayKeys(Loc.T(keymap.Own || !keymap.HasOwn ? "KeysTip" : "KeysOffTip"));
        ShowKeyRows();
    }

    private void KeyClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is KeyRow row) RecordFor(row == recording ? null : row);
    }

    public void RecordFor(KeyRow? row)
    {
        StopKeys();
        if (row is not null) UseOwnKeys(true);  // the new key joins the user's others, and a taken one is seen
        recording = row;
        if (row is not null) SayKeys(Loc.T("KeysRecordTip"));
        ShowKeyRows();
    }

    // The rows beside the one Tab has come to are shown with it. They are built only in view, and a held Tab would find
    // none after the last one and leave the list. Under the mouse nothing moves, or the click would miss
    private void KeyFocused(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (Mouse.LeftButton == MouseButtonState.Pressed || (e.NewFocus as FrameworkElement)?.DataContext is not KeyRow row) return;
        if (KeysList.ItemContainerGenerator.ContainerFromItem(row) is FrameworkElement { ActualHeight: > 0 and var height } shown)
            shown.BringIntoView(new Rect(0, -height, 1, 3 * height));
    }

    private void KeyLost(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (recording is not null && (sender as FrameworkElement)?.DataContext == recording) StopKeys();
    }

    // While a key is being recorded every key is the answer. False: the key does what it always does.
    public bool RecordKey(Key key, ModifierKeys modifiers)
    {
        if (recording is not { } row)
        {
            if (clash is null || key != Key.Escape) return false;
            StopKeys();
            return true;
        }
        if (Shortcut.IsModifier(key)) return true;  // the rest of the combination is still to come
        // Tab goes on to the next element, or the keyboard could not leave the row
        if (key == Key.Tab && !modifiers.HasFlag(ModifierKeys.Control)) { StopKeys(); return false; }
        if (key == Key.Escape) { StopKeys(); return true; }
        if (key == Key.Back && modifiers == ModifierKeys.None) { ChangeKeys(() => keymap.Clear(row.Id)); return true; }
        var shortcut = Shortcut.Of(key, modifiers);
        var answer = Keymap.Check(keymap.Slot(row.Id), shortcut);
        if (answer != KeyAnswer.Fine) { SayKeys(Loc.Format("Keys" + answer, shortcut), problem: true); return true; }
        if (keymap.Owner(row.Id, shortcut) is { } owner)
        {
            StopKeys();
            clash = (row, shortcut);
            SayKeys(Loc.Format("KeysTaken", shortcut, owner.Name()), replace: true, problem: true);
            KeysReplace.Focus();
            return true;
        }
        ChangeKeys(() => keymap.Set(row.Id, shortcut));
        return true;
    }

    public void ReplaceKey()
    {
        if (clash is not { } asked) return;
        var owner = keymap.Owner(asked.Row.Id, asked.Shortcut);
        ChangeKeys(() => keymap.Set(asked.Row.Id, asked.Shortcut));
        if (owner is not null) SayKeys(Loc.Format(keymap.Of(owner.Id).Count == 0 ? "KeysLeft" : "KeysGiven", asked.Shortcut, owner.Name()));
        KeysSearch.Focus();
    }

    private void KeyResetClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is KeyRow row) ResetKey(row.Id);
    }

    public void ResetKey(string id)
    {
        KeySlot? owner = null;
        ChangeKeys(() => owner = keymap.Reset(id));
        if (owner is not null) SayKeys(Loc.Format("KeysHeld", string.Join(", ", keymap.Slot(id).Usual), owner.Name()), problem: true);
    }

    public void ResetKeys()
    {
        ChangeKeys(keymap.ResetAll);
        UseOwnKeys(true);
    }

    private void ChangeKeys(Action change)
    {
        change();
        settings.Save();
        TakeKeys();
        StopKeys();
        LabelWindow();
    }
}

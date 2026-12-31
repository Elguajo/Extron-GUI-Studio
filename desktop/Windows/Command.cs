using System.Windows.Input;

namespace Editor.Windows;

// A key with its modifiers and how both are written in a menu: "Ctrl+Shift+S"
public sealed record Shortcut(Key Key, ModifierKeys Modifiers = ModifierKeys.None)
{
    // The number pad gives the same as the digits and signs above the letters
    public bool Matches(Key key, ModifierKeys modifiers) => modifiers == Modifiers && Letter(key) == Key;

    public static Shortcut Of(Key key, ModifierKeys modifiers) => new(Letter(key), modifiers);

    public static bool IsModifier(Key key) => key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;

    private static Key Letter(Key key) => key switch
    {
        >= Key.NumPad0 and <= Key.NumPad9 => Key.D0 + (key - Key.NumPad0),
        Key.Add => Key.OemPlus,
        Key.Subtract => Key.OemMinus,
        _ => key
    };

    private string Before => (Modifiers.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (Modifiers.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") +
        (Modifiers.HasFlag(ModifierKeys.Shift) ? "Shift+" : "");

    // As settings.json keeps it, by WPF's name of the key: "Ctrl+Alt+D0"
    public string Code => Before + Key;

    // null: not a key
    public static Shortcut? Parse(string? code)
    {
        var parts = (code ?? "").Split('+', StringSplitOptions.TrimEntries);
        var modifiers = ModifierKeys.None;
        foreach (string part in parts[..^1])
        {
            var one = part.ToLowerInvariant() switch { "ctrl" => ModifierKeys.Control, "alt" => ModifierKeys.Alt, "shift" => ModifierKeys.Shift, _ => ModifierKeys.None };
            if (one == ModifierKeys.None) return null;
            modifiers |= one;
        }
        // Enum.TryParse takes numbers too: "5" would be some other key
        return parts[^1] is [var first, ..] && !char.IsDigit(first) && first != '-' && !parts[^1].Contains(',') && Enum.TryParse(parts[^1], true, out Key key) && key != Key.None ? Of(key, modifiers) : null;
    }

    public override string ToString() => Before + Key switch
    {
        >= Key.D0 and <= Key.D9 => ((char)('0' + (Key - Key.D0))).ToString(),
        Key.OemPlus => "=", Key.OemMinus => "−", Key.OemComma => ",", Key.OemQuotes => "'", Key.OemPipe => "\\",
        Key.OemOpenBrackets => "[", Key.OemCloseBrackets => "]", Key.OemPeriod => ".", Key.OemQuestion => "/", Key.OemSemicolon => ";", Key.OemTilde => "`",
        Key.Left => "←", Key.Right => "→", Key.Up => "↑", Key.Down => "↓", Key.PageUp => "Page Up", Key.PageDown => "Page Down",
        Key.Multiply => "Num *", Key.Divide => "Num /", Key.Decimal => "Num .",
        var key => key.ToString()
    };
}

// What the editor can do, once (05-034): the menu, the keys, the command search, the arrange panel and the context
// menus all take the name, the keys, "can it run now" and the action from here. The first key is the one shown.
public sealed class Command(string id, Action run, Func<bool> can, params Shortcut[] keys)
{
    public string Id => id;
    // The usual ones at first, then the user's (Keymap)
    public IReadOnlyList<Shortcut> Shortcuts { get; set; } = keys;
    public Func<string> Name { get; init; } = () => Loc.T(id);
    // A switch: whether it is on
    public Func<bool>? On { get; init; }
    // The picture it has in the menu: only the few that lead there
    public string? Icon { get; init; }
    // Its keys work while a field is typed into
    public bool WhileTyping { get; init; }
    // Off: the menu does not show it. The command search, Settings › Keys and the panels the user fills still have it.
    public bool InMenu { get; init; } = true;
    // A key that something else reads: a tool's letter, Esc, Alt+F4
    public string? OtherKey { get; set; }

    public string Text => Name();
    public string Keys => Shortcuts.Count > 0 ? Shortcuts[0].ToString() : OtherKey ?? "";
    // After a name: " (Ctrl+S)", or nothing without a key
    public string Hint => Keys == "" ? "" : $" ({Keys})";
    public string Label => Text + Hint;
    public bool Has(Key key, ModifierKeys modifiers) => Shortcuts.Any(shortcut => shortcut.Matches(key, modifiers));
    public bool Can => can();

    // False: it cannot run now and nothing happened
    public bool Run()
    {
        if (!Can) return false;
        run();
        return true;
    }
}

// A menu or a submenu. Its entries are read when it opens: Command, CommandMenu or null for a line.
public sealed record CommandMenu(string Id, Func<IReadOnlyList<object?>> Entries)
{
    public CommandMenu(string id, params object?[] entries) : this(id, () => entries) { }

    // Every command in it, with the submenus that lead there: "Layer › Align"
    public IEnumerable<(Command Command, string Path)> All(string path = "") => Entries().SelectMany(entry => entry switch
    {
        Command command => [(command, path)],
        CommandMenu menu => menu.All(path == "" ? Loc.T(menu.Id) : $"{path} › {Loc.T(menu.Id)}"),
        _ => Enumerable.Empty<(Command, string)>()
    });
}

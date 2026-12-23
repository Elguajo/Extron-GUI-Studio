using System.Windows.Input;

namespace Extron.Studio.Windows;

// A key with its modifiers and how both are written in a menu: "Ctrl+Shift+S"
public sealed record Shortcut(Key Key, ModifierKeys Modifiers = ModifierKeys.None)
{
    // The number pad gives the same as the digits and signs above the letters
    public bool Matches(Key key, ModifierKeys modifiers) => modifiers == Modifiers && Letter(key) == Key;

    private static Key Letter(Key key) => key switch
    {
        >= Key.NumPad0 and <= Key.NumPad9 => Key.D0 + (key - Key.NumPad0),
        Key.Add => Key.OemPlus,
        Key.Subtract => Key.OemMinus,
        _ => key
    };

    public override string ToString() =>
        (Modifiers.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "") + (Modifiers.HasFlag(ModifierKeys.Alt) ? "Alt+" : "") +
        (Modifiers.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + Key switch
        {
            >= Key.D0 and <= Key.D9 => ((char)('0' + (Key - Key.D0))).ToString(),
            Key.OemPlus => "=", Key.OemMinus => "−", Key.OemComma => ",", Key.OemQuotes => "'", Key.OemPipe => "\\",
            Key.OemOpenBrackets => "[", Key.OemCloseBrackets => "]",
            var key => key.ToString()
        };
}

// What the editor can do, once (05-034): the menu, the keys, the command search, the arrange panel and the context
// menus all take the name, the keys, "can it run now" and the action from here. The first key is the one shown.
public sealed class Command(string id, Action run, Func<bool> can, params Shortcut[] keys)
{
    public string Id => id;
    public IReadOnlyList<Shortcut> Shortcuts => keys;
    public Func<string> Name { get; init; } = () => Loc.T(id);
    // A switch: whether it is on
    public Func<bool>? On { get; init; }
    // Its keys work while a field is typed into
    public bool WhileTyping { get; init; }
    // A key that something else reads: a tool's letter, Esc, Alt+F4
    public string? OtherKey { get; init; }

    public string Text => Name();
    public string Keys => keys.Length > 0 ? keys[0].ToString() : OtherKey ?? "";
    public string Label => Keys == "" ? Text : $"{Text} ({Keys})";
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

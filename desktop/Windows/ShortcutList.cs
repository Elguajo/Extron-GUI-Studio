namespace Editor.Windows;

// One key of a combination, and what stands before the next one: "+" inside it, "or" between two, nothing at the end
public sealed record KeyPart(string Text, string After)
{
    // A screen reader says the key and the sign after it, not the record's dump
    public override string ToString() => After.Length == 0 ? Text : $"{Text} {After}";
}

// A line of the shortcuts window (05-073). Keys: every way to do the same, each as its keys in order.
public sealed class ShortcutRow(string name, string group, IReadOnlyList<IReadOnlyList<string>> keys, bool changed = false)
{
    public string Name => name;
    public string Group => group;
    // Not the usual keys: the user's own
    public bool Changed => changed;
    public string Text => keys.Count == 0 ? "—" : string.Join(", ", keys.Select(way => string.Join("+", way)));
    public string Spoken => $"{name}: {Text}";

    public IReadOnlyList<KeyPart> Parts { get; } = keys.Count == 0 ? [new("—", "")] :
        [.. keys.SelectMany((way, at) => way.Select((key, i) => new KeyPart(key, i < way.Count - 1 ? "+" : at < keys.Count - 1 ? Loc.T("KeyOr") : "")))];

    // Every word typed has to be in the name, the group or the keys, as in Settings › Keys
    public bool Has(IEnumerable<string> words) => words.All(word => $"{name} {group} {Text}".Contains(word, StringComparison.CurrentCultureIgnoreCase));

    public static IReadOnlyList<string> Split(Shortcut shortcut) => shortcut.ToString().Split('+');
}

public static class ShortcutList
{
    // What is done with the mouse or a key that is never given away (Keymap.Check); docs/manual/shortcuts.md has the same
    private static readonly (string Name, string Group, string[][] Keys)[] Fixed =
    [
        ("FixedMenu", "GeneralTab", [["F10"]]),
        ("FixedLeave", "ToolsName", [["Esc"]]),
        ("FixedHand", "ToolsName", [["KeySpace"]]),
        ("FixedAdd", "EditMenu", [["Shift", "KeyClick"]]),
        ("FixedCopy", "EditMenu", [["Alt", "KeyDrag"]]),
        ("FixedKey", "LayerMenu", [["Alt", "KeyClick"]]),
        ("FixedInside", "LayerMenu", [["Ctrl", "KeyClick"]]),
        ("FixedNudge", "EditMenu", [["KeyArrows"]]),
        ("FixedNudgeFar", "EditMenu", [["Shift", "KeyArrows"]])
    ];

    // The tools, then the menu in its order; each group ends with its fixed keys. Only what has a key, or lost it by the
    // user's choice.
    public static IReadOnlyList<ShortcutRow> Read(Keymap keymap, CommandMenu menu)
    {
        var rows = new List<ShortcutRow>();
        void Add(string id, string name, string group, string? other)
        {
            var keys = keymap.Of(id).Select(ShortcutRow.Split).ToList();
            if (keys.Count == 0 && other is not null) keys.Add(other.Split('+'));
            if (keys.Count > 0 || keymap.Changed(id)) rows.Add(new(name, group, keys, keymap.Changed(id)));
        }
        foreach (var slot in keymap.Slots.Where(slot => slot.Tool)) Add(slot.Id, slot.Name(), Loc.T("ToolsName"), null);
        var known = keymap.Slots.Select(slot => slot.Id).ToHashSet();
        foreach (var (command, path) in menu.All().Where(item => known.Contains(item.Command.Id)))
            Add(command.Id, command.Text.TrimEnd('…'), path == "" ? Loc.T("GeneralTab") : path.Split(" › ")[0], command.OtherKey);
        rows.AddRange(Fixed.Select(one => new ShortcutRow(Loc.T(one.Name), Loc.T(one.Group),
            [.. one.Keys.Select(way => way.Select(key => key.StartsWith("Key", StringComparison.Ordinal) ? Loc.T(key) : key).ToList())])));
        return [.. rows.GroupBy(row => row.Group).SelectMany(group => group)];
    }
}

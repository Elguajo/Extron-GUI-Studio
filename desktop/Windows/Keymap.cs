using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// What can be given a key of the user's own (05-067): a command of the menu or a tool of the bottom bar
public sealed record KeySlot(string Id, Func<string> Name, IReadOnlyList<Shortcut> Usual)
{
    // Its keys work while a field is typed into, so they may not be the text's
    public bool WhileTyping { get; init; }
    public bool Tool { get; init; }
    // A tool's mode; null: both. Two tools that never meet may have the same letter.
    public EditorMode? Mode { get; init; }

    public bool Meets(KeySlot other) => Mode is null || other.Mode is null || Mode == other.Mode;
}

// Whether a key may be given. Reserved: the editor or Windows needs it as it is.
public enum KeyAnswer { Fine, Reserved, NeedsLetter, NeedsModifier, Typing }

// The keys in use: the usual ones, and over them those the user chose. saved is AppSettings.Keys and holds only what was
// chosen, so a new version's usual keys come through; an empty list is "no key". A chosen key always wins over a usual
// one, and what the file has wrong is passed over: a hand-edited file cannot leave two commands on one key or take Esc.
public sealed class Keymap
{
    private readonly Dictionary<string, List<string>> saved;
    private readonly Dictionary<string, IReadOnlyList<Shortcut>> current = [];
    private bool own;

    public Keymap(IReadOnlyList<KeySlot> slots, Dictionary<string, List<string>> saved, bool own = true)
    {
        (Slots, this.saved, this.own) = (slots, saved, own);
        Resolve();
    }

    public IReadOnlyList<KeySlot> Slots { get; }
    public KeySlot Slot(string id) => Slots.First(slot => slot.Id == id);
    public IReadOnlyList<Shortcut> Of(string id) => current[id];
    public bool Changed(string id) => !current[id].SequenceEqual(Slot(id).Usual);
    public bool AnyChanged => Slots.Any(slot => Changed(slot.Id));
    // Chosen keys are kept, in use or not
    public bool HasOwn => Slots.Any(slot => saved.ContainsKey(slot.Id));
    // Off: the usual keys work and the chosen ones wait (05-073). A key is changed only while it is on.
    public bool Own
    {
        get => own;
        set { own = value; Resolve(); }
    }

    // The one that has this key already
    public KeySlot? Owner(string id, Shortcut shortcut)
    {
        var slot = Slot(id);
        return Slots.FirstOrDefault(other => other.Id != id && other.Meets(slot) && current[other.Id].Contains(shortcut));
    }

    public static KeyAnswer Check(KeySlot slot, Shortcut shortcut)
    {
        var (key, modifiers) = (shortcut.Key, shortcut.Modifiers);
        bool ctrl = modifiers.HasFlag(ModifierKeys.Control), alt = modifiers.HasFlag(ModifierKeys.Alt);
        bool bare = !ctrl && !alt;
        bool arrow = key is Key.Left or Key.Right or Key.Up or Key.Down;
        if (Shortcut.IsModifier(key) || modifiers.HasFlag(ModifierKeys.Windows) ||
            key is Key.None or Key.Escape or Key.Enter or Key.Space or Key.Back or Key.Apps or Key.Snapshot or Key.ImeProcessed or Key.DeadCharProcessed or Key.System ||
            key == Key.Tab && (!ctrl || alt) || arrow && bare ||  // the focus; the arrows move the layer
            key == Key.F4 && alt || key == Key.F10 && bare || key == Key.Delete && ctrl && alt)
            return KeyAnswer.Reserved;
        if (slot.Tool) return modifiers == ModifierKeys.None && key is >= Key.A and <= Key.Z ? KeyAnswer.Fine : KeyAnswer.NeedsLetter;
        if (!slot.WhileTyping) return KeyAnswer.Fine;
        if (bare) return key is >= Key.F1 and <= Key.F24 ? KeyAnswer.Fine : KeyAnswer.NeedsModifier;
        return !alt && (arrow || key is Key.A or Key.C or Key.V or Key.X or Key.Y or Key.Z or Key.Home or Key.End or Key.Delete or Key.Insert)
            ? KeyAnswer.Typing : KeyAnswer.Fine;
    }

    // The key becomes the only one of this command; whoever had it loses it
    public void Set(string id, Shortcut shortcut)
    {
        var slot = Slot(id);
        if (Check(slot, shortcut) != KeyAnswer.Fine) throw new ArgumentException($"'{shortcut}' cannot be given to '{id}'.", nameof(shortcut));
        foreach (var other in Slots.Where(other => other.Id != id && other.Meets(slot)))
            if (saved.TryGetValue(other.Id, out var chosen)) chosen?.RemoveAll(text => Shortcut.Parse(text) == shortcut);
        Keep(slot, [shortcut]);
    }

    public void Clear(string id) => Keep(Slot(id), []);

    // Gives the usual keys back, but for those another command was given; that one is returned
    public KeySlot? Reset(string id)
    {
        saved.Remove(id);
        Resolve();
        return Slot(id).Usual.Except(current[id]).Select(shortcut => Owner(id, shortcut)).FirstOrDefault(owner => owner is not null);
    }

    public void ResetAll()
    {
        saved.Clear();
        Resolve();
    }

    private void Keep(KeySlot slot, List<Shortcut> chosen)
    {
        if (chosen.SequenceEqual(slot.Usual)) saved.Remove(slot.Id); else saved[slot.Id] = [.. chosen.Select(shortcut => shortcut.Code)];
        Resolve();
    }

    private void Resolve()
    {
        current.Clear();
        bool Free(KeySlot slot, Shortcut shortcut) => !Slots.Any(other => other.Id != slot.Id && other.Meets(slot) && current.GetValueOrDefault(other.Id)?.Contains(shortcut) == true);
        foreach (var slot in Slots)
        {
            if (!own || !saved.TryGetValue(slot.Id, out var texts) || texts is null) continue;
            var chosen = texts.Select(Shortcut.Parse).OfType<Shortcut>().Distinct().Where(shortcut => Check(slot, shortcut) == KeyAnswer.Fine && Free(slot, shortcut)).ToList();
            if (chosen.Count > 0 || texts.Count == 0) current[slot.Id] = chosen;
        }
        foreach (var slot in Slots.Where(slot => !current.ContainsKey(slot.Id)).ToList())
            current[slot.Id] = [.. slot.Usual.Where(shortcut => Free(slot, shortcut))];
    }
}

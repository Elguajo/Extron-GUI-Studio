using System.ComponentModel;

namespace Extron.Studio.Core.Panels;

// The editor's panels as data (05-008, step 7): what a card shows and what a click in it does, with no window. The
// session stays the only source: a panel reads it on every call and keeps nothing but the rows it gave last time.
// A row: a layer, a screen or the group of popups (Key null). Kind says which icon fits; the window draws it.
public sealed class PanelRow(string? key, string name, string kind, int level, bool selected, bool? open = null, bool? locked = null, bool hidden = false, bool grouped = false) : INotifyPropertyChanged
{
    public string? Key => key;
    public string Name => name;
    public string Kind => kind;
    public int Level => level;
    public bool? Open => open;  // a group behind a twist; null for a plain row
    public bool Selected { get; private set; } = selected;
    public bool Layer => locked is not null;  // only a layer is locked and hidden (05-071)
    public bool Locked { get; private set; } = locked == true;
    public bool Hidden { get; private set; } = hidden;
    public bool Grouped { get; private set; } = grouped;  // taken on the canvas together with others (05-076)
    public event PropertyChangedEventHandler? PropertyChanged;

    private void Take(PanelRow now)
        => UpdateFlags(now.Selected, now.Locked, now.Hidden, now.Grouped);

    internal void UpdateFlags(bool selected, bool locked, bool hidden, bool grouped)
    {
        if (Selected != selected) { Selected = selected; Tell(nameof(Selected)); }
        if (Locked != locked) { Locked = locked; Tell(nameof(Locked)); }
        if (Hidden != hidden) { Hidden = hidden; Tell(nameof(Hidden)); }
        if (Grouped != grouped) { Grouped = grouped; Tell(nameof(Grouped)); }
    }

    private void Tell(string property) => PropertyChanged?.Invoke(this, new(property));

    // A selection, a lock or a move leaves the list as it was: the same list comes back with its highlights changed, so the
    // window keeps its rows. Add, delete, rename and reorder give a new list.
    internal static IReadOnlyList<PanelRow> Keep(IReadOnlyList<PanelRow> shown, List<PanelRow> now)
    {
        if (shown.Count != now.Count || !shown.Zip(now).All(pair => pair.First.Same(pair.Second))) return now;
        for (int i = 0; i < now.Count; i++) shown[i].Take(now[i]);
        return shown;
    }

    private bool Same(PanelRow other) => (Key, Name, Kind, Level, Open) == (other.Key, other.Name, other.Kind, other.Level, other.Open);
}

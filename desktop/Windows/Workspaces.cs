using System.Text.Json.Serialization;

namespace Editor.Windows;

// Where the panels stand and which are there, all at once (05-125). What stands on them is not a part of it: the tools,
// the Control Panel's items and the sections are the same in every workspace.
public sealed record PanelState(Dictionary<string, PanelLayout> Panels, string? SideTab = null,
    bool ScreensFolded = false, bool LayersFolded = false, bool ControlBarHidden = false);

// One the user keeps under a name
public sealed record OwnWorkspace(string Name, PanelState Saved);

// The workspaces, as Illustrator's Window › Workspace. Each keeps what was moved in it until it is reset, so to look into
// another one costs nothing. settings.Panels and its neighbours are always the one in use; Left holds the others as they were left.
public sealed class Workspaces
{
    public const string Usual = "Essentials", Compact = "Compact";
    public static readonly IReadOnlyList<string> BuiltIn = [Usual, Compact];

    public string Current { get; set; } = Usual;
    public List<OwnWorkspace> Own { get; set; } = [];
    public Dictionary<string, PanelState> Left { get; set; } = [];

    [JsonIgnore] public bool CurrentIsOwn => Own.Any(one => one.Name == Current);

    // The arrangement a reset gives back
    public PanelState SavedOf(string name) => Own.FirstOrDefault(one => one.Name == name)?.Saved ?? name switch
    {
        // The lists and the inspector share the right side as tabs: the canvas gets the left one
        Compact => new(new() { ["LeftPanel"] = new(Side: Core.Panels.DockSide.Right), ["RightPanel"] = new(Side: Core.Panels.DockSide.Right) }, "LeftPanel"),
        _ => new([])
    };

    // now: how the panels stand in the one that is left. Returns how they stand in the other
    public PanelState Go(string name, PanelState now)
    {
        if (name == Current || !Has(name)) return now;
        Left[Current] = now;
        Current = name;
        return Left.Remove(name, out var left) ? left : SavedOf(name);
    }

    public bool Has(string name) => BuiltIn.Contains(name) || Own.Any(one => one.Name == name);

    // The user's own one whose name differs in nothing but the case; null: the name is free
    public OwnWorkspace? Named(string name) => Own.FirstOrDefault(one => one.Name.Equals(name.Trim(), StringComparison.CurrentCultureIgnoreCase));

    // A name of a built-in one, as the file has it or as the menu shows it, is taken for good
    public static bool Reserved(string name) => BuiltIn.Any(id => new[] { id, Loc.T("Workspace" + id) }.Contains(name.Trim(), StringComparer.CurrentCultureIgnoreCase));

    // Under a new name, or in the place of the one that has it. It is the one in use from then on; the one that was left
    // stays as it was left.
    public void Keep(string name, PanelState now)
    {
        name = name.Trim();
        if (name == "" || Reserved(name)) throw new ArgumentException($"A workspace cannot be named '{name}'.", nameof(name));
        var old = Named(name);
        if (old is null || old.Name != Current) Left[Current] = now;
        if (old is not null)
        {
            Left.Remove(old.Name);
            Own[Own.IndexOf(old)] = new(name, now);
        }
        else Own.Add(new(name, now));
        Current = name;
    }

    public void Rename(string name)
    {
        name = name.Trim();
        if (!CurrentIsOwn || name == "" || Reserved(name) || (Named(name) is { } other && other.Name != Current)) throw new ArgumentException($"The workspace cannot be named '{name}'.", nameof(name));
        int at = Own.FindIndex(one => one.Name == Current);
        Own[at] = Own[at] with { Name = name };
        Current = name;
    }

    // The one in use; the usual one takes its place
    public PanelState Delete(PanelState now)
    {
        if (!CurrentIsOwn) return now;
        string gone = Current;
        var next = Go(Usual, now);
        Left.Remove(gone);
        Own.RemoveAll(one => one.Name == gone);
        return next;
    }

    // What a hand-edited file may have wrong
    public void Mend()
    {
        static PanelState? Fit(PanelState? state) => state is null ? null : state with
        {
            Panels = (state.Panels ?? []).Where(one => one.Value is not null).ToDictionary(one => one.Key, one => one.Value),
            SideTab = state.SideTab is "LeftPanel" or "RightPanel" ? state.SideTab : null
        };
        Own = [.. (Own ?? []).Where(one => one is { Saved: not null } && !string.IsNullOrWhiteSpace(one.Name) && !BuiltIn.Contains(one.Name))
            .DistinctBy(one => one.Name).Select(one => one with { Saved = Fit(one.Saved)! })];
        if (Current is null || !Has(Current)) Current = Usual;
        Left = (Left ?? []).Where(one => one.Value is not null && one.Key != Current && Has(one.Key)).ToDictionary(one => one.Key, one => Fit(one.Value)!);
    }
}

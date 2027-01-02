using Editor.Core.Model;

namespace Editor.Core.Editing;

public sealed partial class EditorSession
{
    // ---------- Cut, copy and paste (05-075) ----------

    private readonly string origin = Guid.NewGuid().ToString("N");
    private (string Text, HashSet<string> Targets)? cutBindings;

    public LayerClip CopySelection()
    {
        RequireEdit();
        cutBindings = null;
        return Document.TakeLayers(Taken, origin);
    }

    // The clip is taken first and the layers go once it is safe: a clipboard that refuses loses nothing
    public void CutSelection(Action<LayerClip> keep)
    {
        RequireEdit();
        var clip = Document.TakeLayers(Taken, origin);
        var targets = Document.Bindings.Where(binding => !binding.Missing).Select(binding => binding.Target)
            .Intersect(clip.Layers.Select(LayerClip.KeyOf), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (targets.Count > 0) clip.CutToken = Guid.NewGuid().ToString("N");
        keep(clip);
        cutBindings = null;
        DeleteSelection();
        targets.RemoveWhere(key => Layer(key) is not null);
        if (targets.Count > 0) cutBindings = (clip.Write(), targets);
    }

    // Onto the screen shown, round a point of it, as Illustrator pastes into the middle of the view; no point: the middle
    // of the screen. A layer that lies just there already is not covered: the pasted ones step aside.
    public void Paste(LayerClip clip, (double X, double Y)? middle = null)
    {
        RequireEdit();
        var frame = clip.Bounds;
        var (x, y) = middle ?? (Size.Width / 2.0, Size.Height / 2.0);
        PasteTo(clip, x - frame.Width / 2, y - frame.Height / 2);
    }

    // The top left corner at a point of the screen shown, as Figma's Paste here (05-134), moved back into the screen
    public void PasteHere(LayerClip clip, double x, double y)
    {
        RequireEdit();
        PasteTo(clip, x, y);
    }

    private void PasteTo(LayerClip clip, double left, double top)
    {
        var frame = clip.Bounds;
        double dx = Within(left, frame.Width, Size.Width) - frame.X, dy = Within(top, frame.Height, Size.Height) - frame.Y;
        var taken = Screen(ActiveScreen).Layers.Select(layer => layer.Rect).ToHashSet();
        var first = LayerClip.RectOf(clip.Layers[0]);
        while (taken.Contains(first with { X = first.X + dx, Y = first.Y + dy })) (dx, dy) = (dx + Document.CopyShift, dy + Document.CopyShift);
        Put(clip, [ActiveScreen], dx, dy);

        static double Within(double start, double length, int room) => length >= room ? 0 : Math.Clamp(Math.Round(start), 0, room - length);
    }

    public void PasteInPlace(LayerClip clip)
    {
        RequireEdit();
        Put(clip, [ActiveScreen], 0, 0);
    }

    // Illustrator's Paste on All Artboards: the same place on every page. Not on the popups, which stand over the pages,
    // and not where the copied layers still lie: the second ones would hide there, each with IDs of its own. The screen
    // shown comes first, so cut layers keep their IDs on it. False: no page is left.
    public bool PasteOnPages(LayerClip clip)
    {
        RequireEdit();
        var pages = PagesFor(clip);
        if (pages.Count == 0) return false;
        Put(clip, pages, 0, 0);
        return true;
    }

    private IReadOnlyList<string> PagesFor(LayerClip clip) => [.. Screens.Where(screen => screen.Kind == ScreenKind.Page && !Holds(screen, clip))
        .Select(screen => screen.Key).OrderBy(key => key != ActiveScreen)];

    private bool Holds(ScreenView screen, LayerClip clip)
    {
        if (clip.Origin != origin) return false;
        var there = screen.Layers.ToDictionary(layer => layer.Key, layer => layer.Rect);
        return clip.Layers.All(layer => there.TryGetValue(LayerClip.KeyOf(layer), out var rect) && rect == LayerClip.RectOf(layer));
    }

    // One undo step. What landed on the screen shown is selected.
    private void Put(LayerClip clip, IReadOnlyList<string> screens, double dx, double dy)
    {
        bool home = clip.Origin == origin;
        // The clipboard alone cannot authorize reuse of a missing binding target. Only the exact
        // clip issued by this session's successful cut can restore it, once.
        var restoring = home && cutBindings is { } cut && cut.Text == clip.Write() ? cut.Targets : null;
        var pasted = Document.PasteLayers(clip, screens, dx, dy, home, restoring);
        cutBindings = null;
        if (screens[0] == ActiveScreen) Selected = [.. pasted.Keys.Take(clip.Count)];
        Commit(history.Apply(_ => pasted.Document));
    }

    // ---------- Groups (05-076) ----------

    // Groups folded to one row in the list of layers (05-145). A view of the project, as the screen shown: it lives as long
    // as the project is open and is neither saved nor undone.
    internal HashSet<string> FoldedGroups { get; } = new(StringComparer.Ordinal);

    // The layers of its screen grouped with this one, itself among them; alone without a group
    public IReadOnlyList<string> GroupOf(string key)
    {
        if (Layer(key)?.Group is not { } group) return [key];
        return [.. OwnerOf(key)!.Layers.Where(layer => layer.Group == group).Select(layer => layer.Key)];
    }

    // What a click on the layer takes: its whole group in Design. A part of the group selected already means the work is
    // inside it, so the next click there takes one layer too (Illustrator's isolation, Figma's entered group). Logic links
    // one button whatever it is grouped with.
    public IReadOnlyList<string> Reach(string key, bool alone = false)
    {
        if (alone || !CanEdit || Layer(key)?.Group is null) return [key];
        var group = GroupOf(key);
        return Selected.Count > 0 && Selected.Count < group.Count && Selected.All(group.Contains) ? [key] : group;
    }

    public void Pick(string key, bool alone = false) => SelectTogether(Reach(key, alone), key);

    // Shift+click with the group in mind: all of it comes in or goes out
    public void TogglePick(string key, bool alone = false)
    {
        var reach = Reach(key, alone);
        if (IsSelected(key)) SelectMany(Selected.Where(other => !reach.Contains(other)).ToList());
        else if (Selection is null || OwnerOf(key)?.Key != OwnerOf(Selection)?.Key) SelectTogether(reach, key);
        else SelectTogether([.. Selected, .. reach], key);
    }

    // False when the selection is one whole group already
    public bool CanGroup => CanEdit && Selected.Count > 1 && SelectedGroup is null;
    public bool CanUngroup => CanEdit && Selected.Any(key => GroupOf(key).Count > 1);
    public void GroupSelection()
    {
        if (!CanGroup) return;
        // The new group may get the name of one that is gone: it starts open
        FoldedGroups.IntersectWith(Screens.SelectMany(screen => screen.Layers).Select(layer => layer.Group).OfType<string>());
        Set(d => d.GroupLayers(Selected));
    }
    // The group that is the whole selection (05-145), null for a part of one or more than one
    public string? SelectedGroup => Selected.Count > 1 && Layer(Selection)?.Group is { } group && GroupOf(Selection!) is var all && all.Count == Selected.Count && all.All(IsSelected) ? group : null;
    public string GroupName(string group) => NameOf(group, Screens.SelectMany(screen => screen.Layers).Where(layer => layer.Group == group));
    internal static string NameOf(string group, IEnumerable<LayerView> layers) => layers.Select(layer => layer.GroupName).FirstOrDefault(name => name is not null) ?? DocumentRules.TitleOf(group);
    public void NameGroup(string name)
    {
        if (SelectedGroup is not null) Set(d => d.NameGroup(Selected, name));
    }

    public void UngroupSelection() { if (CanUngroup) Set(d => d.UngroupLayers(Selected)); }

    // ---------- Everything locked or hidden back at once (05-075) ----------

    // On the screen shown, as Select all. They come back selected, as in Illustrator, so the same can be locked again.
    public bool CanUnlockAll => CanEdit && Screen(ActiveScreen).Layers.Any(layer => layer.Locked);
    public bool CanShowAll => CanEdit && Screen(ActiveScreen).Layers.Any(layer => layer.Hidden);
    public void UnlockAll() => Release(layer => layer.Locked, (d, keys) => d.LockLayers(keys, false));
    public void ShowAll() => Release(layer => layer.Hidden, (d, keys) => d.HideLayers(keys, false));

    private void Release(Func<LayerView, bool> held, Func<Document, IReadOnlyCollection<string>, Document> change)
    {
        RequireEdit();
        List<string> keys = [.. Screen(ActiveScreen).Layers.Where(held).Select(layer => layer.Key)];
        if (keys.Count == 0) return;
        Selected = keys;
        Set(d => change(d, keys));
    }
}

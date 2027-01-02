using Editor.Core.Editing;

namespace Editor.Core.Panels;

// The layers of the screen shown, the front one on top, as PopkaStudio's list. A group has a row of its own over its front
// layer (05-145): folded, it stands for all of them; open, they keep their places in the stack, other layers between them too.
public sealed class LayerList(EditorSession session)
{
    private IReadOnlyList<PanelRow> rows = [];
    private IReadOnlyList<LayerView> read = [];  // what the rows were made of, back first
    private (string? Main, int Count) followed;
    private (bool Hide, bool On, HashSet<string> Keys, int At)? swipe;
    private bool numbers;

    public string Title => session.Blank ? "" : session.Screen(session.ActiveScreen).Name;

    // The number of a layer beside its name, where the program gives one that people set (NumberRule)
    public bool Numbers { get => numbers; set { numbers = value; read = []; } }

    private IReadOnlyList<LayerView> Layers => session.Blank ? [] : session.Screen(session.ActiveScreen).Layers;

    public IReadOnlyList<PanelRow> Rows()
    {
        var layers = Layers;
        // Front first. A group that lost all but one layer is none
        var groups = layers.Reverse().Where(layer => layer.Group is not null).GroupBy(layer => layer.Group!).Where(group => group.Count() > 1)
            .ToDictionary(group => group.Key, group => group.ToList(), StringComparer.Ordinal);
        Follow(groups);
        if (groups.Count == 0 && Stand(layers))
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var layer = layers[layers.Count - 1 - i];
                rows[i].UpdateFlags(session.IsSelected(layer.Key), Locked(layer), Hidden(layer), false);
            }
            read = layers;
            PanelRow.Join(rows, _ => false);
            return rows;
        }
        var whole = groups.Values.Where(group => group.All(layer => session.IsSelected(layer.Key))).SelectMany(group => group).Select(layer => layer.Key).ToHashSet(StringComparer.Ordinal);
        var now = new List<PanelRow>();
        var headed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var layer in layers.Reverse())
        {
            var group = layer.Group is { } name ? groups.GetValueOrDefault(name) : null;
            bool folded = group is not null && session.FoldedGroups.Contains(layer.Group!);
            if (group is not null && headed.Add(layer.Group!)) now.Add(Head(layer.Group!, group, folded));
            if (!folded) now.Add(new PanelRow(layer.Key, layer.Name, layer.Kind, group is null ? 0 : 1, session.IsSelected(layer.Key),
                locked: Locked(layer), hidden: Hidden(layer), grouped: group is not null, note: NoteOf(layer)));
        }
        read = layers;
        rows = PanelRow.Keep(rows, now);
        foreach (var row in rows) row.Gutter = headed.Count > 0;
        PanelRow.Join(rows, row => row.Key is { } key && whole.Contains(key));
        return rows;
    }

    // Without groups the rows are the layers one by one: while nothing they say has changed, they are not made again (05-019)
    private bool Stand(IReadOnlyList<LayerView> layers)
    {
        if (rows.Count != layers.Count) return false;
        for (int i = 0; i < rows.Count; i++)
        {
            int at = layers.Count - 1 - i;
            var (layer, row) = (layers[at], rows[i]);
            if (row.Key != layer.Key || row.Name != layer.Name || row.Kind != layer.Kind || row.Level != 0) return false;
            if (!(at < read.Count && ReferenceEquals(read[at], layer)) && row.Note != NoteOf(layer)) return false;
        }
        return true;
    }

    // Folded, a head also shows that a part of its group is selected
    private PanelRow Head(string group, List<LayerView> layers, bool folded) => new(null, EditorSession.NameOf(group, layers), "group", 0,
        folded ? layers.Any(layer => session.IsSelected(layer.Key)) : layers.All(layer => session.IsSelected(layer.Key)), !folded,
        layers.All(Locked), layers.All(Hidden), group: group);

    private string? NoteOf(LayerView layer) =>
        numbers && ControlBar.EditedNumber is { } number && (layer.Look.Number ??= LayerSearch.NumberAt(layer, number.Path)) is { Length: > 0 } note ? note : null;

    // One layer of a folded group taken elsewhere, on the canvas or by the search, opens the group: its row is to be seen.
    // Folding the group after that is the user's own wish and stays.
    private void Follow(Dictionary<string, List<LayerView>> groups)
    {
        var now = (session.Selection, session.Selected.Count);
        if (now == followed) return;
        followed = now;
        if (session.Layer(session.Selection)?.Group is { } group && groups.TryGetValue(group, out var layers) && !layers.All(layer => session.IsSelected(layer.Key)))
            session.FoldedGroups.Remove(group);
    }

    public void Fold(string group)
    {
        followed = (session.Selection, session.Selected.Count);
        if (!session.FoldedGroups.Remove(group)) session.FoldedGroups.Add(group);
    }

    // Where the layer is seen: its own row or the head of its folded group. -1: on another screen.
    public int RowOf(string key)
    {
        var shown = Rows();
        string? group = session.Layer(key)?.Group;
        for (int i = 0; i < shown.Count; i++)
            if (shown[i].Key == key || group is not null && shown[i].Group == group && shown[i].Open == false) return i;
        return -1;
    }

    // The layers a row stands for, back first
    public IReadOnlyList<string> LayersOf(PanelRow row) => row.Key is { } key ? [key]
        : row.Group is { } group ? [.. Layers.Where(layer => layer.Group == group).Select(layer => layer.Key)] : [];

    // The head of an open group stands for nothing where its layers have rows of their own
    private IReadOnlyList<string> Seen(PanelRow row) => row.Open == true ? [] : LayersOf(row);

    // ---------- A click ----------

    // A click as in Figma's layers: toggle (Ctrl) adds or takes out a layer, range (Shift) selects the rows from the
    // main layer to this one. Logic selects one layer whatever is held.
    public void Pick(string key, bool range = false, bool toggle = false)
    {
        if (session.CanEdit && range && Stretch([key], RowOf(key))) return;
        if (session.CanEdit && toggle) session.ToggleSelection(key);
        else session.Select(key);
    }

    // The head of a group takes all of it. Logic selects one layer, so there the head only folds.
    public void PickGroup(string group, bool range = false, bool toggle = false)
    {
        var shown = Rows();
        int at = shown.ToList().FindIndex(row => row.Group == group);
        if (at < 0) return;
        if (!session.CanEdit) { Fold(group); return; }
        var keys = LayersOf(shown[at]);
        if (range && Stretch(keys, at)) return;
        if (!toggle) session.SelectTogether(keys, keys[^1]);
        else if (keys.All(session.IsSelected)) session.SelectMany([.. session.Selected.Except(keys)]);
        else session.SelectTogether([.. session.Selected.Where(key => RowOf(key) >= 0), .. keys.Where(key => !session.IsSelected(key))], keys.Last(key => !session.IsSelected(key)));
    }

    // The row the range began at stays the main one, so the next Shift+click stretches the same range
    private bool Stretch(IReadOnlyList<string> keys, int to)
    {
        if (session.Selection is not { } main || RowOf(main) is var from && from < 0 || to < 0) return false;
        var taken = Rows().Skip(Math.Min(from, to)).Take(Math.Abs(to - from) + 1).SelectMany(Seen).Concat(keys).ToHashSet(StringComparer.Ordinal);
        session.SelectMany([.. Layers.Select(layer => layer.Key).Where(taken.Contains)], main);
        return true;
    }

    // The row's menu works on the whole selection when the row belongs to it, otherwise on that row alone.
    public void Hold(string key)
    {
        if (!session.IsSelected(key)) session.Select(key);
    }

    public void Hold(PanelRow row)
    {
        if (row.Key is { } key) Hold(key);
        else if (LayersOf(row) is { Count: > 0 } keys && !keys.All(session.IsSelected)) session.SelectTogether(keys, keys[^1]);
    }

    // ---------- The drag (05-069) ----------

    // What is dragged goes to a gap between the rows: 0 above the first one, Count below the last. It lands right in front
    // of the next row that stays, so a gap inside the dragged ones gathers them there; below the last one it is the back of
    // the screen. False: everything is dragged.
    public bool Drop(int gap)
    {
        if (!session.CanEdit || session.Selection is null) return false;
        var shown = Rows();
        if (shown.Skip(Math.Clamp(gap, 0, shown.Count)).SelectMany(row => Seen(row).Reverse()).FirstOrDefault(key => !session.IsSelected(key)) is { } under)
            session.PlaceSelection(under, above: true);
        else if (Layers.FirstOrDefault(layer => !session.IsSelected(layer.Key)) is { } back) session.PlaceSelection(back.Key, above: false);
        else return false;
        return true;
    }

    // ---------- The lock and the eye ----------

    // The row's own lock and eye: that layer alone, whatever is selected, as in Figma
    public void ToggleLock(string key) => session.Lock([key], !session.Layer(key)!.Locked);
    public void ToggleHidden(string key) => session.Hide([key], !session.Layer(key)!.Hidden);

    // A group's: all of it. Partly locked it is locked first.
    public void ToggleLock(PanelRow row) => session.Lock(LayersOf(row), !row.Locked);
    public void ToggleHidden(PanelRow row) => session.Hide(LayersOf(row), !row.Hidden);

    // Pressed on a lock or an eye and drawn over the rows (05-145): each row passed gets what the first one gets. The list
    // shows it at once, the document changes when the button is let go, so it is one undo step and Esc leaves nothing.
    public bool Swiping => swipe is not null;

    public void BeginSwipe(int at, bool hide)
    {
        if (!session.CanEdit || at < 0 || at >= Rows().Count) return;
        var row = rows[at];
        swipe = (hide, !(hide ? row.Hidden : row.Locked), [.. LayersOf(row)], at);
    }

    // The mouse may jump over rows, they count as passed
    public void SwipeTo(int at)
    {
        if (swipe is not { } under) return;
        at = Math.Clamp(at, 0, rows.Count - 1);
        int from = Math.Min(under.At, at);
        foreach (string key in rows.Skip(from).Take(Math.Max(under.At, at) - from + 1).SelectMany(Seen)) under.Keys.Add(key);
        swipe = under with { At = at };
    }

    public void EndSwipe(bool keep)
    {
        if (swipe is not { } done) return;
        swipe = null;
        string[] keys = [.. Layers.Select(layer => layer.Key).Where(done.Keys.Contains)];
        if (!keep || !session.CanEdit || keys.Length == 0) return;
        if (done.Hide) session.Hide(keys, done.On); else session.Lock(keys, done.On);
    }

    private bool Locked(LayerView layer) => swipe is { Hide: false } under && under.Keys.Contains(layer.Key) ? under.On : layer.Locked;
    private bool Hidden(LayerView layer) => swipe is { Hide: true } under && under.Keys.Contains(layer.Key) ? under.On : layer.Hidden;

    public bool CanRename => session.CanEdit && (session.Selected.Count == 1 || session.SelectedGroup is not null);
}

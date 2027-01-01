using Editor.Core.Model;

namespace Editor.Core.Editing;

// ---------- Smart selection (05-106) ----------

public sealed partial class EditorSession
{
    private (Document Document, IReadOnlyList<string> Selection, SmartSelection? Value)? smart;
    private IReadOnlyList<string> marked = [];

    // The selected layers when they stand evenly and can be moved; the same object until the document or the selection
    // changes. A hidden layer has no place on the canvas to hold it by.
    public SmartSelection? Smart
    {
        get
        {
            if (!CanPlace || Selected.Count < 2 || SelectedLayers.Any(layer => layer.Hidden)) return null;
            if (smart is { } kept && ReferenceEquals(kept.Document, Document) && ReferenceEquals(kept.Selection, Selected)) return kept.Value;
            var found = Document.SmartOf(Selected);
            smart = (Document, Selected, found);
            return found;
        }
    }

    // Those of them chosen by their rings: Delete, Ctrl+D, cut and copy take only these. Another selection drops them.
    public IReadOnlyList<string> Marked => marked.Count > 0 && Smart is not null ? marked : [];

    // add: Shift, one more or one less
    public void Mark(IReadOnlyCollection<string> keys, bool add = false)
    {
        if (Smart is null || keys.Any(key => !IsSelected(key))) return;
        var now = Marked;
        marked = !add ? [.. keys] : keys.All(now.Contains) ? [.. now.Except(keys)] : [.. now.Union(keys)];
    }

    // False: nothing was marked
    public bool ClearMarks()
    {
        bool any = Marked.Count > 0;
        marked = [];
        return any;
    }

    private IReadOnlyList<string> Taken => Marked is { Count: > 0 } some ? some : Selected;

    public void SpaceSmart(LayerAxis axis, double gap) => Set(d => d.SpaceEvenly(Selected, axis, gap, KeyObject));

    // A grid has a gap between its columns and one between its lines. Read as one long row it had none, and a number typed
    // in the inspector pulled it apart like stairs.
    private SmartLayout? EvenGrid => Smart?.Layout is { Axis: null } grid ? grid : null;

    // The gap of the selected layers while a gesture holds them at these rects
    public double? GapAt(IReadOnlyList<PixelRect> rects, LayerAxis axis) => EvenGrid is null ? LayerGeometry.Gap(rects, axis) : SmartLayout.Of(rects)?.Gap(axis);

    // Before the layer that stands in the slot, or behind the last one
    public void MoveSmart(IReadOnlyCollection<string> moved, int slot)
    {
        if (Smart is not { } row) return;
        bool last = slot >= row.Count;
        string target = row.KeysAt(last ? row.Count - 1 : slot).First();
        Set(d => d.MoveInLayout(Selected, moved, target, last));
    }

    public void SwapSmart(string one, string other) => Set(d => d.SwapInLayout(Selected, one, other));

    // The object of this layer gets the rect; when it is marked, the other marked ones change with it
    public void ResizeSmart(string held, PixelRect to) => Set(d => d.ResizeInLayout(Selected, ResizedWith(held), held, to));
    public IReadOnlyList<string> ResizedWith(string held) => Marked.Contains(held) ? Marked : [held];

    // The copies come into the selection and are marked, so the next Ctrl+D or Delete is theirs
    private void DuplicateMarked()
    {
        var copies = Document.DuplicateInLayout(Selected, marked);
        Selected = [.. Selected, .. copies.Keys];
        marked = copies.Keys;
        Commit(history.Apply(_ => copies.Document));
    }
}

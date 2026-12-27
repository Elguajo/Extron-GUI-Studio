using Editor.Core.Editing;

namespace Editor.Core.Panels;

// The layers of the screen shown, the front one on top, as PopkaStudio's list.
public sealed class LayerList(EditorSession session)
{
    private IReadOnlyList<PanelRow> rows = [];

    public string Title => session.Blank ? "" : session.Screen(session.ActiveScreen).Name;

    public IReadOnlyList<PanelRow> Rows()
    {
        var layers = session.Blank ? [] : session.Screen(session.ActiveScreen).Layers;
        // A group that lost all but one layer is none
        var groups = layers.Where(layer => layer.Group is not null).GroupBy(layer => layer.Group).Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet();
        if (rows.Count == layers.Count)
        {
            bool same = true;
            for (int i = 0; i < rows.Count; i++)
            {
                var layer = layers[layers.Count - 1 - i];
                var row = rows[i];
                if (row.Key != layer.Key || row.Name != layer.Name || row.Kind != layer.Kind)
                {
                    same = false;
                    break;
                }
            }
            if (same)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    var layer = layers[layers.Count - 1 - i];
                    rows[i].UpdateFlags(session.IsSelected(layer.Key), layer.Locked, layer.Hidden, layer.Group is not null && groups.Contains(layer.Group));
                }
                return rows;
            }
        }
        return rows = PanelRow.Keep(rows, layers.Reverse()
            .Select(layer => new PanelRow(layer.Key, layer.Name, layer.Kind, 0, session.IsSelected(layer.Key), locked: layer.Locked, hidden: layer.Hidden, grouped: layer.Group is not null && groups.Contains(layer.Group))).ToList());
    }

    // A click as in Figma's layers: toggle (Ctrl) adds or takes out a layer, range (Shift) selects the rows from the
    // main layer to this one. Logic selects one layer whatever is held.
    public void Pick(string key, bool range = false, bool toggle = false)
    {
        if (session.CanEdit && range && session.Selection is { } main)
        {
            var keys = session.Screen(session.ActiveScreen).Layers.Select(layer => layer.Key).ToList();
            int from = keys.IndexOf(main), to = keys.IndexOf(key);
            if (from >= 0 && to >= 0)
            {
                // The row the range began at stays the main one, so the next Shift+click stretches the same range
                session.SelectMany(keys.GetRange(Math.Min(from, to), Math.Abs(to - from) + 1), main);
                return;
            }
        }
        if (session.CanEdit && toggle) session.ToggleSelection(key);
        else session.Select(key);
    }

    // The row's menu works on the whole selection when the row belongs to it, otherwise on that row alone.
    public void Hold(string key)
    {
        if (!session.IsSelected(key)) session.Select(key);
    }

    // ---------- The drag (05-069) ----------

    // What is dragged goes to a gap between the rows: 0 above the first one, Count below the last. It lands next to the
    // nearest row that stays, so a gap inside the dragged ones gathers them there. False: everything is dragged.
    public bool Drop(int gap)
    {
        if (!session.CanEdit || session.Selection is null) return false;
        var keys = session.Screen(session.ActiveScreen).Layers.Reverse().Select(layer => layer.Key).ToList();
        gap = Math.Clamp(gap, 0, keys.Count);
        if (keys.Take(gap).LastOrDefault(key => !session.IsSelected(key)) is { } over) session.PlaceSelection(over, above: false);
        else if (keys.Skip(gap).FirstOrDefault(key => !session.IsSelected(key)) is { } under) session.PlaceSelection(under, above: true);
        else return false;
        return true;
    }

    // The row's own lock and eye: that layer alone, whatever is selected, as in Figma
    public void ToggleLock(string key) => session.Lock([key], !session.Layer(key)!.Locked);
    public void ToggleHidden(string key) => session.Hide([key], !session.Layer(key)!.Hidden);

    public bool CanRename => session.CanEdit && session.Selected.Count == 1;
}

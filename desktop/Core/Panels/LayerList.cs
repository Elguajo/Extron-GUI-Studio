namespace Extron.Studio.Core.Panels;

// The layers of the screen shown, the front one on top, as PopkaStudio's list.
public sealed class LayerList(EditorSession session)
{
    private IReadOnlyList<PanelRow> rows = [];

    public string Title => session.Blank ? "" : session.Screen(session.ActiveScreen).Name;

    public IReadOnlyList<PanelRow> Rows() => rows = PanelRow.Keep(rows, session.Blank ? [] : session.Screen(session.ActiveScreen).Layers.Reverse()
        .Select(layer => new PanelRow(layer.Key, layer.Name, layer.Kind, 0, session.IsSelected(layer.Key))).ToList());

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

    public bool CanRename => session.CanEdit && session.Selected.Count == 1;
}

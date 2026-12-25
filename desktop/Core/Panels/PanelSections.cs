namespace Extron.Studio.Core.Panels;

// The sections of the properties panel (05-046): the user puts them in order and takes off those they do not need. What the
// selection has none of is not shown anyway. A property must not get lost in silence, so what was taken off is written
// down by name: a section that comes with a new version is there until the user takes it off.
public static class PanelSections
{
    // Leads to Logic and closes the panel, wherever the others stand
    public const string Behavior = "Behavior";

    // The internal number (05-079): nothing to do with it in Design, so it stands there only once the user puts it there.
    // The order written down then has it, and an earlier Studio passes over the name.
    public const string ObjectId = "ObjectId";

    // Every section in its usual order: the place, the screen's own, what ControlCatalog says of a kind, the IDs
    public static readonly IReadOnlyList<string> All =
        ["Position", "Layout", "Spacing", "Background", "Panel", "Project", "Appearance", "States", "Text", "Fill", "Stroke", "Ids", ObjectId, Behavior];

    // Those that stand there until the user changes something
    public static readonly IReadOnlyList<string> Usual = [.. All.Where(section => section != ObjectId)];

    // Those that stand on the panel, in the user's order. One neither ordered nor taken off comes after the one it usually follows.
    public static IReadOnlyList<string> Shown(IReadOnlyList<string> order, IReadOnlyList<string> hidden)
    {
        var shown = order.Where(All.Contains).Distinct().ToList();
        for (int i = 0; i < Usual.Count; i++)
            if (!shown.Contains(Usual[i])) shown.Insert(i == 0 ? 0 : shown.IndexOf(Usual[i - 1]) + 1, Usual[i]);
        shown.Remove(Behavior);
        shown.Add(Behavior);
        return [.. shown.Where(section => !hidden.Contains(section))];
    }

    // What to write down for the sections that shall stand there
    public static (List<string> Order, List<string> Hidden) Saved(IReadOnlyList<string> shown)
    {
        List<string> hidden = [.. Usual.Except(shown)];
        return Shown([], hidden).SequenceEqual(Shown(shown, hidden)) ? ([], hidden) : ([.. shown], hidden);
    }

    // The sections of a selection as they stand on the panel
    public static IReadOnlyList<T> Arrange<T>(IReadOnlyList<T> sections, IReadOnlyList<string> shown, Func<T, string> key) =>
        [.. sections.Where(section => shown.Contains(key(section)) || !All.Contains(key(section))).OrderBy(section => shown.Contains(key(section)) ? shown.ToList().IndexOf(key(section)) : shown.Count)];
}

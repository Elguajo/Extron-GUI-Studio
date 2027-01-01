using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Core.Panels;

// Screens as PopkaStudio's tree: the pages, the popups in a group behind a twist, the special one (SpecialScreen) when it is on.
// Row kinds: start (the start page), page, popups (the group), popup, special.
public sealed class ScreenList(EditorSession session, bool popupsOpen = true)
{
    private IReadOnlyList<PanelRow> rows = [];

    // The window hands it on to the next project, so a folded group stays folded.
    public bool PopupsOpen { get; private set; } = popupsOpen;

    public IReadOnlyList<PanelRow> Rows()
    {
        if (session.Blank) return rows = PanelRow.Keep(rows, []);
        PanelRow Row(ScreenView screen, string kind, int level = 0) => new(screen.Key, screen.Name, kind, level, screen.Key == session.ActiveScreen);
        IEnumerable<ScreenView> Of(ScreenKind kind) => session.Screens.Where(screen => screen.Kind == kind);

        var now = Of(ScreenKind.Page).Select(screen => Row(screen, session.IsStart(screen.Key) ? "start" : "page")).ToList();
        if (Of(ScreenKind.Popup).Any())
        {
            now.Add(new PanelRow(null, "Popup", "popups", 0, false, PopupsOpen));
            if (PopupsOpen) now.AddRange(Of(ScreenKind.Popup).Select(screen => Row(screen, "popup", 1)));
        }
        now.AddRange(Of(ScreenKind.Special).Select(screen => Row(screen, "special")));
        return rows = PanelRow.Keep(rows, now);
    }

    public void TogglePopups() => PopupsOpen = !PopupsOpen;

    // A new popup is seen in the tree at once.
    public void Add(bool popup)
    {
        if (popup) PopupsOpen = true;  // first: adding the screen shows the tree again
        session.AddScreen(popup);
    }

    // ---------- The drag (05-134) ----------

    // The gap nearest to the one asked for where this screen may stand: pages among the pages, popups under their group.
    // Gaps are counted over all rows, 0 above the first one.
    public int GapFor(string key, int gap)
    {
        var (first, count) = Kin(key);
        return Math.Clamp(gap, first, first + count);
    }

    public void Drop(string key, int gap)
    {
        var (first, _) = Kin(key);
        int from = session.Screens.Where(screen => screen.Kind == session.Screen(key).Kind).TakeWhile(screen => screen.Key != key).Count();
        int to = GapFor(key, gap) - first;
        session.ReorderScreen(key, to > from ? to - 1 : to);  // it leaves its own row first
    }

    private (int First, int Count) Kin(string key)
    {
        bool popup = session.Screen(key).Kind == ScreenKind.Popup;
        int pages = session.Screens.Count(screen => screen.Kind == ScreenKind.Page);
        return popup ? (pages + 1, session.Screens.Count(screen => screen.Kind == ScreenKind.Popup)) : (0, pages);
    }

    public bool CanStart(string key) => session.CanEdit && session.Screen(key).Kind == ScreenKind.Page && !session.IsStart(key);
    public bool CanRename(string key) => session.CanEdit && session.Screen(key).Kind != ScreenKind.Special;
    public bool CanCopy(string key) => session.CanCopyScreen(key);
    public bool CanDelete(string key) => session.CanDeleteScreen(key);
    public bool SpecialOn => session.Screens.Any(screen => screen.Kind == ScreenKind.Special);
}

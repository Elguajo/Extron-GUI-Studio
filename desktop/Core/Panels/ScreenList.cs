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

    public bool CanStart(string key) => session.CanEdit && session.Screen(key).Kind == ScreenKind.Page && !session.IsStart(key);
    public bool CanRename(string key) => session.CanEdit && session.Screen(key).Kind != ScreenKind.Special;
    public bool SpecialOn => session.Screens.Any(screen => screen.Kind == ScreenKind.Special);
}

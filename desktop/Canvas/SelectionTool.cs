using Extron.Studio.Core;

namespace Extron.Studio.Canvas;

// MoveOrToggle and MoveOrSelect: a drag moves the whole selection, so what the click means waits for a release
// without a movement: with Shift it takes the layer out, without it leaves only this layer selected (Figma).
public enum SelectionAction { None, Move, MoveOrToggle, MoveOrSelect, Marquee, Pan, FocusScreen }

// Resolve a press after the active tool and resize handles have had first refusal.
// alone: Ctrl is held, so a grouped layer is taken without its group.
// Only the window controls pointer capture and the available viewport.
public static class SelectionTool
{
    public static SelectionAction Press(EditorSession session, Camera camera, double x, double y, bool doubleClick, bool shift = false, bool alone = false)
    {
        if (session.Trying) return SelectionAction.None;
        var hit = SceneLayout.Hit(session, camera, x, y);
        if (hit is not { } spot)
        {
            if (session.Screens.Count > 1)
            {
                foreach (var page in SceneLayout.Place(session))
                {
                    var center = camera.ToView(page.X + session.Size.Width / 2.0, page.Y);
                    if (Math.Abs(y - center.Y + 28) > 12 ||
                        Math.Abs(x - center.X) > Math.Min(110, camera.Scale * (session.Size.Width + SceneLayout.Gap) / 2)) continue;
                    session.ShowScreen(page.Screen.Key);
                    return doubleClick ? SelectionAction.FocusScreen : SelectionAction.None;
                }
            }
            if (session.Mode == EditorMode.Logic) return SelectionAction.Pan;
            return session.CanEdit ? SelectionAction.Marquee : SelectionAction.None;
        }
        // A double click on a screen in Logic opens it in Design (PopkaStudio: Map → Edit)
        if (doubleClick && session.Mode == EditorMode.Logic)
        {
            if (session.Selection is null || session.OwnerOf(session.Selection)?.Key != spot.Screen.Key) session.ShowScreen(spot.Screen.Key);
            session.SetMode(EditorMode.Design);
            return SelectionAction.None;
        }
        var key = session.PickAt(spot.Screen, spot.X, spot.Y);
        if (key is null)
        {
            if (session.ActiveScreen != spot.Screen.Key) session.ShowScreen(spot.Screen.Key);
            if (doubleClick) return SelectionAction.FocusScreen;
            return session.CanEdit ? SelectionAction.Marquee : SelectionAction.None;
        }
        if (!session.CanEdit)
        {
            if (session.Selected is not [var only] || only != key) session.Select(key);
            return SelectionAction.None;
        }
        if (!session.IsSelected(key))
        {
            if (shift) session.TogglePick(key, alone);
            else session.Pick(key, alone);
            return SelectionAction.Move;
        }
        // Inside a group: a double click, or Ctrl, takes the layer itself (05-076)
        if ((doubleClick || alone) && !shift && session.GroupOf(key).Count > 1)
        {
            session.Pick(key, alone: true);
            return SelectionAction.Move;
        }
        bool several = session.Selected.Count > 1;
        session.SelectMany(session.Selected, key);  // the held layer leads the group
        return shift ? SelectionAction.MoveOrToggle : several ? SelectionAction.MoveOrSelect : SelectionAction.Move;
    }
}

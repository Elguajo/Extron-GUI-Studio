using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Canvas;

// What a press asks of the window: a gesture to hold, or a change of the view, which belongs to the window.
// Text: the layer whose words are to be typed.
public readonly record struct PressResult(ICanvasTool? Tool = null, bool Pan = false, bool FocusScreen = false, bool Canvas = false, string? Text = null);

// What lies under the mouse while no button is down: a link's end or line, else a layer, and the selected layer's grip.
// Copies: with Alt held a drag from here pulls out a copy (05-139).
public readonly record struct HoverResult(string? Layer, string? Link, Grip Grip, SmartHandle? Smart = null, bool Copies = false);

// What the right button was pressed on (05-134): the point in the pixels of the screen shown, null beside it, and all the
// layers there, the front one first. Own: the menu is the selection's. Screen null: between the screens.
public readonly record struct MenuSpot(ScreenView? Screen, (double X, double Y)? At, IReadOnlyList<LayerView> Layers, bool Own);

// Which tool takes the pointer (05-026). The window passes the point and the active tool and holds the
// gesture it gets; it names none of them.
public static class CanvasInput
{
    // tool: what ToolChoice says is active. outlines: the outline view is on, and a layer is taken by its line
    public static PressResult Press(EditorSession session, Camera camera, string tool, double x, double y, bool twice, bool shift, bool alt = false, bool ctrl = false,
        OutlineLook? outlines = null, bool keyByClick = false)
    {
        if (tool == ToolChoice.Hand) return new(Pan: true);
        if (tool == ToolChoice.Canvas) return new(Canvas: true);
        if (ToolCatalog.Get(tool) is { Begin: { } begin } info && info.In(session.Mode) && !session.Trying) return new(begin(session, camera, x, y));
        // Logic: a link's arrow is taken by its end, wherever it stands
        if (RetargetLinkTool.Begin(session, camera, x, y) is { } end) return new(end);
        // An arrow by its line; a button under it is taken first (05-084)
        if (LinkCurves.LineAt(session, camera, x, y) is { } line)
        {
            session.SelectLink(line);
            return default;
        }
        // Marked ones in an even row are resized each by its own frame, and the row makes room (05-106)
        if (SmartHandles.SizeAt(session, camera, x, y) is { } size) return new(new SmartSizeTool(session, size.Slot, size.Grip, x, y));
        // The selected layer's corners and sides resize it, even where they stand outside the screen
        if (SceneLayout.GripAt(session, camera, x, y) is var grip && grip != Grip.None)
            return new(new MoveResizeTool(session, session.Selection!, grip, x, y));
        // The handles of an even row stand over its layers (05-106). With Alt the ring is the layer under it: a copy or the key object (05-136)
        if (SmartHandles.At(session, camera, x, y) is { } smart && !(alt && smart.Axis is null))
            return new(smart.Axis is null ? new SmartOrderTool(session, smart, x, y, add: shift, swap: ctrl) : new SmartGapTool(session, smart, x, y));
        var action = SelectionTool.Press(session, camera, x, y, twice, shift, ctrl, outlines, alt, keyByClick);
        return action switch
        {
            SelectionAction.Move or SelectionAction.MoveOrToggle or SelectionAction.MoveOrSelect or SelectionAction.MoveOrKey =>
                new(new MoveResizeTool(session, session.Selection!, Grip.None, x, y, action, copy: alt)),
            SelectionAction.Marquee => new(new MarqueeTool(session, camera, x, y, shift, outlines?.Hidden == true)),
            SelectionAction.MoveScreen => new(new MoveScreenTool(session, camera, session.ActiveScreen, x, y)),
            SelectionAction.Pan => new(Pan: true),
            SelectionAction.FocusScreen => new(FocusScreen: true),
            // Several may still be selected: the one under the mouse, as the click before it left it
            SelectionAction.Text => new(Text: Under(session, camera, x, y, outlines)!.Value.Key),
            _ => default
        };
    }

    // The right button, in Design. It selects as a click does, but for a selected layer that lies at the point: that one stays,
    // under others or locked. A name of a screen stands for the screen.
    public static MenuSpot Menu(EditorSession session, Camera camera, double x, double y, OutlineLook? outlines = null)
    {
        var spot = SceneLayout.Hit(session, camera, x, y);
        IReadOnlyList<LayerView> layers = spot is { } at ? EditorSession.LayersAt(at.Screen, at.X, at.Y) : [];
        bool own = layers.Any(layer => session.IsSelected(layer.Key));
        if (!own && Under(session, camera, x, y, outlines) is { Key: { } key })
        {
            if (!session.IsSelected(key)) session.Pick(key);
            own = true;
        }
        var screen = own ? session.Screen(session.ActiveScreen) : spot?.Screen ?? SceneLayout.NameAt(session, camera, x, y);
        if (!own)
        {
            if (screen is not null && screen.Key != session.ActiveScreen) session.ShowScreen(screen.Key);
            if (session.Selection is not null) session.Select(null);
        }
        return new(screen, spot is { } inside && inside.Screen.Key == session.ActiveScreen ? (inside.X, inside.Y) : null, layers, own);
    }

    // The screen under the mouse and what a click takes there. In the outline view a layer may stand out of its screen.
    internal static (ScreenView Screen, string? Key)? Under(EditorSession session, Camera camera, double x, double y, OutlineLook? outlines)
    {
        var hit = SceneLayout.Hit(session, camera, x, y);
        if (outlines is not null && OutlineView.Works(session))
            return OutlineView.PickAt(session, camera, x, y, outlines) is { } line ? line : hit is { } page ? (page.Screen, null) : null;
        return hit is { } at ? (at.Screen, session.PickAt(at.Screen, at.X, at.Y)) : null;
    }

    public static HoverResult Hover(EditorSession session, Camera camera, double x, double y, OutlineLook? outlines = null, bool alt = false)
    {
        var link = LinkCurves.EndAt(session, camera, x, y) ?? LinkCurves.LineAt(session, camera, x, y);
        var layer = link is null ? Under(session, camera, x, y, outlines)?.Key : null;
        var grip = SceneLayout.GripAt(session, camera, x, y);
        var smart = link is null && grip == Grip.None ? SmartHandles.At(session, camera, x, y) : null;
        // As in Press: with Alt the ring is the layer under it
        if (alt && smart is { Axis: null }) smart = null;
        return new(layer, link, grip, smart, Copies: alt && session.CanEdit && layer is not null && grip == Grip.None && smart is null);
    }
}

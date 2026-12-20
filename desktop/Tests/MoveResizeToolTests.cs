using Extron.Studio.Canvas;
using Extron.Studio.Core;

internal static partial class Program
{
    static void CheckMoveResizeTool(EditorSession layout, string key, PixelRect start)
    {
        var session = new EditorSession(layout.Document);
        session.Select(key);
        var camera = new Camera(2, 20, 10);
        using (var move = new MoveResizeTool(session, key, Grip.None, 840, 730))
        {
            Check(!move.Update(camera, 842, 732, false, false) && move.Preview is null,
                "subthreshold motion allocates no preview");
            Check(move.Update(camera, 843, 730, false, true) && move.Preview is not null,
                "three view pixels start the gesture at double zoom");
            move.Update(camera, 880, 740, true, true);
            Check(move.Preview?.Rect == start with { X = 420 } && !session.CanUndo && session.RectOf(key) == start,
                "axis-locked move previews without editing");
            move.Update(camera, move.LastX, move.LastY, false, true);
            Check(move.Preview?.Rect == start with { X = 420, Y = 355 }, "modifier change reuses the last pointer");
        }
        Check(!session.CanUndo && session.RectOf(key) == start, "disposing a gesture cancels its preview");
        using var resize = new MoveResizeTool(session, key, Grip.Right, 980, 750);
        resize.Update(camera, 1000, 750, false, true);
        resize.Commit();
        resize.Commit();
        Check(session.RectOf(key) == new PixelRect(390, 350, 100, 40) && resize.Preview is null &&
            session.Undo() && !session.CanUndo && session.RectOf(key) == start,
            "centred resize commits once and releases its preview");
        using var stale = new MoveResizeTool(session, key, Grip.None, 840, 730);
        stale.Update(camera, 880, 740, false, true);
        session.Select(null);
        stale.Commit();
        Check(!session.CanUndo && session.CanRedo && session.RectOf(key) == start,
            "a stale gesture leaves the redo branch intact");
    }
}

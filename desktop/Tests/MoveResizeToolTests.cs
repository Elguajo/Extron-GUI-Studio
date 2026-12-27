using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;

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

        CheckMoveRelease(layout, key, start, camera);
    }

    static void CheckMoveRelease(EditorSession layout, string key, PixelRect start, Camera camera)
    {
        var session = new EditorSession(layout.Document);
        string other = session.Screens[0].Layers.First(layer => layer.Key != key).Key;
        var otherStart = session.RectOf(other);
        var at = camera.ToView(start.X + 15, start.Y + 15);
        var before = session.Document.Serialize();

        MoveResizeTool Press(bool shift)
        {
            session.SelectMany([other, key]);
            var action = SelectionTool.Press(session, camera, at.X, at.Y, false, shift);
            return new MoveResizeTool(session, key, Grip.None, at.X, at.Y, action);
        }

        using (ICanvasTool toggle = Press(shift: true))
        {
            toggle.Update(camera, at.X + 2, at.Y + 2, false, false);
            Check(session.Selected.Count == 2, "the move tool defers a Shift click below the threshold");
            toggle.Release();
            toggle.Release();
            Check(session.Selected.SequenceEqual([other]) && !session.CanUndo, "the move tool settles a Shift click once on release");
        }
        using (ICanvasTool select = Press(shift: false))
        {
            select.Release();
            Check(session.Selected.SequenceEqual([key]) && !session.CanUndo, "the move tool settles a plain click to one layer without history");
        }
        using (ICanvasTool lost = Press(shift: true))
        {
            Check(lost.CommitOnLostCapture, "a move elects to commit on capture loss");
            lost.Commit();
            Check(session.Selected.Count == 2 && session.Document.Serialize() == before && !session.CanUndo,
                "capture loss before the threshold does not settle the click");
        }
        using (ICanvasTool cancelled = Press(shift: true)) cancelled.Dispose();
        Check(session.Selected.Count == 2 && !session.CanUndo, "disposing a pending selection click keeps the group");
        using (ICanvasTool stale = Press(shift: true))
        {
            session.Select(other);
            stale.Release();
            Check(session.Selected.SequenceEqual([other]) && !session.CanUndo, "a stale click cannot change the new selection");
        }
        using (ICanvasTool move = Press(shift: true))
        {
            move.Update(camera, at.X + 20, at.Y, false, true);
            move.Release();
            Check(session.Selected.Count == 2 && session.RectOf(key).X == start.X + 10 && session.RectOf(other).X == otherStart.X + 10 &&
                session.Undo() && !session.CanUndo && session.Document.Serialize() == before, "release beyond the threshold moves the group in one undo without toggling selection");
        }
    }
}

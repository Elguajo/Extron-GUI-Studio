using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// A pink ring (05-106). A click marks the object, Shift one more; a drag takes it, or all the marked ones, to another
// place of the row. Everything stays until the release: a pale copy follows the mouse and a blue line shows the place.
// Ctrl swaps the held one with the object under the mouse.
public sealed class SmartOrderTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly SmartSelection smart;
    private readonly Placed page;
    private readonly int slot;
    private readonly bool add;
    private readonly double fromX, fromY;
    private double lastX, lastY;
    private bool moved, swap;

    // Where it goes when let go now: before the slot, or behind the last one
    public int Target { get; private set; }
    // With Ctrl: the slot it changes places with, null over none
    public int? Other { get; private set; }
    // The line that shows the place, in panel pixels of the page: a grid has one at the end of a line too
    private (PixelRect Beside, bool After) mark;

    public SmartOrderTool(EditorSession session, SmartHandle held, double x, double y, bool add, bool swap)
    {
        this.session = session;
        smart = session.Smart!;
        page = SmartHandles.PageOf(session)!;
        slot = Target = held.Slot;
        (this.add, this.swap) = (add, swap);
        (fromX, fromY) = (lastX, lastY) = (x, y);
    }

    public bool IsCurrent => ReferenceEquals(session.Smart, smart);
    private IReadOnlyCollection<string> Held => smart.KeysAt(slot);
    // A marked one takes the other marked ones along, but only one can change places with another
    private IReadOnlyCollection<string> Moving => !swap && Held.All(session.Marked.Contains) ? session.Marked : Held;

    public bool ControlChanged(Camera camera, bool down)
    {
        if (swap == down) return false;
        swap = down;
        return moved && Find(camera);
    }

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        if (!moved && Math.Abs(x - fromX) < MoveResizeTool.Threshold && Math.Abs(y - fromY) < MoveResizeTool.Threshold) return false;
        if (moved && x == lastX && y == lastY) return false;
        (moved, lastX, lastY) = (true, x, y);
        return Find(camera);
    }

    private bool Find(Camera camera)
    {
        var (wx, wy) = camera.ToWorld(lastX, lastY);
        double x = wx - page.X, y = wy - page.Y;
        int columns = smart.Layout.Columns, count = smart.Count;
        Other = Enumerable.Range(0, count).Cast<int?>().FirstOrDefault(i => i != slot && smart.FrameAt(i!.Value) is var r && x >= r.X && x < r.Right && y >= r.Y && y < r.Bottom);
        // The line whose middle is nearest, then the place in it by the middles of its objects
        int line = columns == 1 ? 0 : Enumerable.Range(0, (count + columns - 1) / columns).MinBy(l =>
            Math.Abs(LayerGeometry.Bounds(Line(l).Select(smart.FrameAt)) is { } r ? r.Y + r.Height / 2.0 - y : 0));
        var places = columns == 1 ? [.. Enumerable.Range(0, count)] : Line(line).ToList();
        int before = places.Count(i => smart.FrameAt(i) is var r && (columns == 1 ? r.Y + r.Height / 2.0 < y : r.X + r.Width / 2.0 < x));
        Target = places[0] + before;
        mark = before < places.Count ? (smart.FrameAt(places[before]), false) : (smart.FrameAt(places[^1]), true);
        return true;

        IEnumerable<int> Line(int l) => Enumerable.Range(l * columns, Math.Min(columns, count - l * columns));
    }

    public void Release()
    {
        if (moved) Commit();
        else if (IsCurrent) session.Mark(Held, add);
    }

    public void Commit()
    {
        if (!moved || !IsCurrent) return;
        var moving = Moving;
        session.Mark(moving);
        if (!swap) session.MoveSmart(moving, Target);
        else if (Other is { } other) session.SwapSmart(Held.First(), smart.KeysAt(other).First());
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!IsCurrent) return;
        if (!moved)
        {
            SmartHandles.DrawRing(canvas, SmartHandles.MiddleOf(smart.FrameAt(slot), camera, page), full: true);
            return;
        }
        var moving = Moving.ToHashSet(StringComparer.Ordinal);
        float dx = (float)(lastX - fromX), dy = (float)(lastY - fromY);
        var origin = camera.ToView(page.X, page.Y);
        using (var pale = new SKPaint { Color = SKColors.White.WithAlpha(170) })
        {
            canvas.SaveLayer(pale);
            canvas.Translate(origin.X + dx, origin.Y + dy);
            canvas.Scale((float)camera.Scale);
            foreach (var layer in session.SelectedLayers) if (moving.Contains(layer.Key)) LayerPainters.Draw(canvas, session, layer);
            canvas.Restore();
        }
        if (!swap) DrawPlace(canvas, camera);
        else if (Other is { } other) CanvasRenderer.Outline(canvas, View(smart.FrameAt(other), camera), 3);
        var ring = SmartHandles.MiddleOf(smart.FrameAt(slot), camera, page);
        SmartHandles.DrawRing(canvas, new(ring.X + dx, ring.Y + dy), full: true);
    }

    // In the middle of the gap, or as far outside at the ends
    private void DrawPlace(SKCanvas canvas, Camera camera)
    {
        bool down = smart.Layout.Columns == 1;
        var rect = View(mark.Beside, camera);
        double gap = smart.Layout.GapAfter(0, down ? LayerAxis.Vertical : LayerAxis.Horizontal)!.Value * camera.Scale;
        float half = (float)Math.Clamp(gap / 2, 0, 12);
        float at = down ? mark.After ? rect.Bottom + half : rect.Top - half : mark.After ? rect.Right + half : rect.Left - half;
        var (a, b) = down ? (new SKPoint(rect.Left, at), new SKPoint(rect.Right, at)) : (new SKPoint(at, rect.Top), new SKPoint(at, rect.Bottom));
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true, StrokeWidth = 5, StrokeCap = SKStrokeCap.Round };
        using var blue = new SKPaint { Color = Palette.Frame, IsAntialias = true, StrokeWidth = 3, StrokeCap = SKStrokeCap.Round };
        canvas.DrawLine(a, b, white);
        canvas.DrawLine(a, b, blue);
    }

    private SKRect View(PixelRect rect, Camera camera)
    {
        var a = camera.ToView(page.X + rect.X, page.Y + rect.Y);
        var b = camera.ToView(page.X + rect.Right, page.Y + rect.Bottom);
        return new(a.X, a.Y, b.X, b.Y);
    }

    public void Dispose() { }
}

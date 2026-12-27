using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// A side or a corner of a marked object in an even row, column or grid (05-106): it follows the mouse, the other marked
// ones change as many times, and the rest make room with the gaps they had. Shift keeps the proportions, Alt the middle.
public sealed class SmartSizeTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly SmartSelection smart;
    private readonly Placed page;
    private readonly string held;
    private readonly IReadOnlyList<string> resized;
    private readonly Grip grip;
    private readonly PixelRect start;
    private readonly (LayerAxis, IReadOnlyCollection<string>)? row;
    private readonly double fromX, fromY;
    private double lastX, lastY;

    // Where the held one stands now
    public PixelRect Rect { get; private set; }
    public CanvasRenderer.DragPreview? Preview { get; private set; }

    public SmartSizeTool(EditorSession session, int slot, Grip grip, double x, double y)
    {
        this.session = session;
        this.grip = grip;
        smart = session.Smart!;
        page = SmartHandles.PageOf(session)!;
        held = smart.KeysAt(slot).First();
        resized = session.ResizedWith(held);
        start = Rect = smart.FrameAt(slot);
        row = smart.Layout.Axis is { } axis ? (axis, [.. session.Selected.Except(resized)]) : null;
        (fromX, fromY) = (lastX, lastY) = (x, y);
    }

    public bool IsCurrent => ReferenceEquals(session.Smart, smart);
    public bool ModifiersChanged(Camera camera, bool shift, bool alt) => Update(camera, lastX, lastY, shift, alt);

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        (lastX, lastY) = (x, y);
        double vx = x - fromX, vy = y - fromY;
        if (!IsCurrent || (Preview is null && Math.Abs(vx) < MoveResizeTool.Threshold && Math.Abs(vy) < MoveResizeTool.Threshold)) return false;
        double shareX = alt || !(grip.HasFlag(Grip.Left) || grip.HasFlag(Grip.Right)) ? 1 : smart.Share(resized, held, LayerAxis.Horizontal, grip.HasFlag(Grip.Right));
        double shareY = alt || !(grip.HasFlag(Grip.Top) || grip.HasFlag(Grip.Bottom)) ? 1 : smart.Share(resized, held, LayerAxis.Vertical, grip.HasFlag(Grip.Bottom));
        double dx = vx / camera.Scale * shareX, dy = vy / camera.Scale * shareY;
        // With several growing toward the mouse the side does not stand where its own rect says: nothing to snap to
        var (rect, guides) = (shareX, shareY) == (1, 1)
            ? Snapping.Apply(start, grip, dx, dy, camera.Scale, page.Screen, session.Size, session.Selected, shift, alt, row: row)
            : (LayerGeometry.Resize(start, grip, dx, dy, shift), default);
        if (Preview is { } shown && rect == Rect && guides == shown.Guides) return false;
        Rect = rect;
        var preview = Preview ??= new(session, session.Selected);
        preview.Place(rect == start ? session.SelectedLayers.ToDictionary(layer => layer.Key, layer => layer.Rect) : smart.Resized(resized, held, rect));
        preview.Guides = guides;
        return true;
    }

    // As any resize: a lost mouse keeps what is seen
    public bool CommitOnLostCapture => true;

    public void Commit()
    {
        bool changed = IsCurrent && Preview is not null && Rect != start;
        Dispose();
        if (changed) session.ResizeSmart(held, Rect);
    }

    // The inspector has the size of the whole row, so the held one says its own
    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!IsCurrent || Preview is null) return;
        var frame = CanvasRenderer.ToView(camera, page, Rect);
        SmartHandles.DrawLabel(canvas, FormattableString.Invariant($"{Rect.Width} × {Rect.Height}"), _ => new(frame.MidX, frame.Bottom + 18));
    }

    public void Dispose()
    {
        Preview?.Dispose();
        Preview = null;
    }
}

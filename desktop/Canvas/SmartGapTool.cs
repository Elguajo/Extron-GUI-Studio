using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// A pink bar pulled along its axis: every gap that way becomes the one held, as wide as it was plus the way of the mouse
// (05-106). The first layer stays, or the key object: a bar before it is pulled the other way (05-136). Shift goes by 10 px; at 0 the layers touch and come no closer.
public sealed class SmartGapTool : ICanvasTool
{
    private const int Far = 10;
    private readonly EditorSession session;
    private readonly SmartSelection smart;
    private readonly Placed page;
    private readonly SmartHandle held;
    private readonly LayerAxis axis;
    private readonly double start;
    private readonly int way = 1;
    private readonly double from;
    private double last;

    public double Gap { get; private set; }
    public CanvasRenderer.DragPreview? Preview { get; private set; }

    public SmartGapTool(EditorSession session, SmartHandle held, double x, double y)
    {
        this.session = session;
        this.held = held;
        smart = session.Smart!;
        page = SmartHandles.PageOf(session)!;
        axis = held.Axis!.Value;
        start = Gap = smart.Layout.GapAfter(held.Slot, axis)!.Value;
        from = last = axis == LayerAxis.Horizontal ? x : y;
        if (session.KeyObject is { } key && Side(smart.FrameAt(held.Slot)) < Side(smart.FrameOf(key))) way = -1;
        double Side(PixelRect rect) => axis == LayerAxis.Horizontal ? rect.X : rect.Y;
    }

    public bool IsCurrent => ReferenceEquals(session.Smart, smart);

    public bool Update(Camera camera, double x, double y, bool shift, bool alt) => To(camera, axis == LayerAxis.Horizontal ? x : y, shift);
    public bool ModifiersChanged(Camera camera, bool shift, bool alt) => To(camera, last, shift);

    private bool To(Camera camera, double at, bool shift)
    {
        last = at;
        if (!IsCurrent || (Preview is null && Math.Abs(at - from) < MoveResizeTool.Threshold)) return false;
        double by = way * (at - from) / camera.Scale;
        int step = shift ? (int)Math.Round(by / Far, MidpointRounding.AwayFromZero) * Far : (int)Math.Round(by, MidpointRounding.AwayFromZero);
        double gap = Math.Clamp(start + step, 0, axis == LayerAxis.Horizontal ? session.Size.Width : session.Size.Height);
        if (Preview is not null && gap == Gap) return false;
        Gap = gap;
        // Back at the start it is as it was, with the odd pixel equal gaps may have left
        (Preview ??= new(session, session.Selected)).Place(Rects);
        return true;
    }

    private IReadOnlyDictionary<string, PixelRect> Rects => Gap == start
        ? session.SelectedLayers.ToDictionary(layer => layer.Key, layer => layer.Rect) : smart.Spaced(axis, Gap, session.KeyObject);

    // As a move: a lost mouse keeps what is seen
    public bool CommitOnLostCapture => true;

    public void Commit()
    {
        bool moved = IsCurrent && Preview is not null && Gap != start;
        Dispose();
        if (moved) session.SpaceSmart(axis, Gap);
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!IsCurrent) return;
        var rects = Rects;
        PixelRect At(int slot) => LayerGeometry.Bounds(smart.KeysAt(slot).Select(key => rects[key]))!.Value;
        for (int slot = 0; slot < smart.Count; slot++)
            if (smart.Layout.Next(slot, axis) is { } next && SmartHandles.BarAt(At(slot), At(next), axis, camera, page) is { } bar)
                SmartHandles.DrawBar(canvas, bar, axis, slot == held.Slot ? Gap : null);
    }

    public void Dispose()
    {
        Preview?.Dispose();
        Preview = null;
    }
}

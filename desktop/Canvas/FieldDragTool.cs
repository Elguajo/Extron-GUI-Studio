using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Canvas;

// The name of a field pulled to the left or right (05-104), as Photoshop's scrubby sliders: X, Y, W or H of what is
// selected changes by a pixel for each step of the mouse, whatever the zoom. Shift goes by 10. Several layers change each
// from its own value. Unlike a move on the canvas, a lost mouse drops it: nothing on the canvas was held.
public sealed class FieldDragTool : ICanvasTool
{
    private const int Far = 10;
    private readonly EditorSession session;
    private readonly StudioDocument document;
    private readonly IReadOnlyList<string> keys;
    private readonly IReadOnlyDictionary<string, PixelRect> start;
    private readonly double from;
    private double last;
    private int by;

    public string Field { get; }
    public CanvasRenderer.DragPreview? Preview { get; private set; }

    public static bool Takes(string? field) => field is "X" or "Y" or "W" or "H";

    private FieldDragTool(EditorSession session, string field, double x)
    {
        this.session = session;
        document = session.Document;
        keys = [.. session.Selected];
        start = session.SelectedLayers.ToDictionary(layer => layer.Key, layer => layer.Rect);
        Field = field;
        from = last = x;
    }

    // Null where the field is only read
    public static FieldDragTool? Start(EditorSession session, string field, double x) =>
        Takes(field) && session.CanAlign ? new(session, field, x) : null;

    public bool IsCurrent => session.CanEdit && ReferenceEquals(session.Document, document) && session.Selected.SequenceEqual(keys);

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        last = x;
        if (!IsCurrent || (Preview is null && Math.Abs(x - from) < MoveResizeTool.Threshold)) return false;
        int to = shift ? (int)Math.Round((x - from) / Far, MidpointRounding.AwayFromZero) * Far : (int)Math.Round(x - from, MidpointRounding.AwayFromZero);
        if (Preview is not null && to == by) return false;
        by = to;
        (Preview ??= new(session, keys)).Place(start.ToDictionary(pair => pair.Key, pair => Moved(pair.Value)));
        return true;
    }

    public bool ModifiersChanged(Camera camera, bool shift, bool alt) => Update(camera, last, 0, shift, alt);

    private PixelRect Moved(PixelRect rect) => Field switch
    {
        "X" => rect with { X = Sum(rect.X, int.MinValue) },
        "Y" => rect with { Y = Sum(rect.Y, int.MinValue) },
        "W" => rect with { Width = Sum(rect.Width, 1) },
        _ => rect with { Height = Sum(rect.Height, 1) }
    };

    private int Sum(int value, int least) => (int)Math.Clamp((long)value + by, least, int.MaxValue);

    public void Commit()
    {
        var rects = IsCurrent ? Preview?.Rects() : null;
        Dispose();
        if (rects is not null) session.SetRects(rects);  // back at the start it writes nothing
    }

    public void Dispose()
    {
        Preview?.Dispose();
        Preview = null;
    }
}

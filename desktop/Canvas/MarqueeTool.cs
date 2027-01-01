using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// The selection frame, drawn from empty space of a screen, in Design also from between the screens. It takes the layers it
// touches, as in Figma (05-138), a shape behind other layers only whole; in Logic the buttons, each by itself and a locked
// one too: links ask no more (05-084). Until Commit the session keeps its selection, so dropping the tool cancels the gesture.
public sealed class MarqueeTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly IReadOnlyList<string> kept;  // with Shift the frame adds to what was selected
    private readonly bool shift, hidden;         // hidden: the outline view shows the hidden layers, so they are taken too
    private readonly string? page;                // the screen the frame began on; null in the gap between screens
    private readonly double viewX, viewY, fromX, fromY;
    private double toX, toY;

    // Past the threshold: a shorter movement is a click on empty space
    public bool Active { get; private set; }
    public IReadOnlyList<string> Keys { get; private set; }

    public MarqueeTool(EditorSession session, Camera camera, double x, double y, bool shift, bool hidden = false)
    {
        this.session = session;
        this.shift = shift;
        this.hidden = hidden;
        screens = session.Screens;
        kept = shift ? session.Selected : [];
        Keys = kept;
        (viewX, viewY) = (x, y);
        (fromX, fromY) = (toX, toY) = camera.ToWorld(x, y);
        page = SceneLayout.Hit(session, camera, x, y)?.Screen.Key ?? (kept.Count > 0 ? session.ActiveScreen : null);
    }

    public bool IsCurrent => (session.CanEdit || session.CanLink) && ReferenceEquals(screens, session.Screens);

    // Shift counts at the press, so the keys held later change nothing.
    public bool Update(Camera camera, double x, double y, bool shift = false, bool alt = false)
    {
        if (!IsCurrent) return false;
        if (!Active && Math.Abs(x - viewX) < MoveResizeTool.Threshold && Math.Abs(y - viewY) < MoveResizeTool.Threshold) return false;
        Active = true;
        (toX, toY) = camera.ToWorld(x, y);
        double left = Math.Min(fromX, toX), right = Math.Max(fromX, toX), top = Math.Min(fromY, toY), bottom = Math.Max(fromY, toY);
        // A selection lives on one screen. From the gap it is the nearest screen where the frame touches a layer.
        var found = SceneLayout.Place(session)
            .Where(place => page is null || place.Screen.Key == page)
            .OrderBy(place => Math.Abs(place.X + session.Size.Width / 2.0 - fromX) + Math.Abs(place.Y + session.Size.Height / 2.0 - fromY))
            .Select(place => Whole(place.Screen, Caught(place.Screen, left - place.X, top - place.Y, right - place.X, bottom - place.Y)))
            .FirstOrDefault(keys => keys.Count > 0) ?? [];
        Keys = [.. kept, .. found.Except(kept)];
        return true;
    }

    // A part of a layer is enough, a shared edge is not. A shape with another caught layer on it is taken only whole:
    // otherwise a frame round two buttons would take the card behind them too.
    private List<LayerView> Caught(ScreenView screen, double left, double top, double right, double bottom)
    {
        var touched = screen.Layers.Where(layer => (session.CanLink ? !layer.Hidden && ControlCatalog.RunsLinks(layer.Kind) : layer.Free || hidden && !layer.Locked) &&
            layer.X < right && layer.Rect.Right > left && layer.Y < bottom && layer.Rect.Bottom > top).ToList();
        PixelRect frame = new(left, top, right - left, bottom - top);
        return [.. touched.Where((layer, i) => Inside(layer.Rect, frame) ||
            !(layer.Kind == "shape" && touched.Skip(i + 1).Any(above => Inside(above.Rect, layer.Rect))))];

        static bool Inside(PixelRect inner, PixelRect outer) =>
            inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;
    }

    // A grouped layer brings its group (05-076)
    private List<string> Whole(ScreenView screen, List<LayerView> found)
    {
        if (session.CanLink) return [.. found.Select(layer => layer.Key)];
        var groups = found.Select(layer => layer.Group).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var keys = found.Select(layer => layer.Key).ToHashSet(StringComparer.Ordinal);
        return [.. screen.Layers.Where(layer => keys.Contains(layer.Key) || layer.Group is { } group && groups.Contains(group)).Select(layer => layer.Key)];
    }

    // A click on empty space clears the selection; with Shift it keeps it, so a miss does not lose the group.
    public void Commit()
    {
        if (!IsCurrent || (!Active && shift)) return;
        session.SelectTogether(Active ? Keys : []);
    }

    public void Dispose() { }

    // The frames show what release will select; the selection itself waits until then
    public bool HidesFrames => Active && IsCurrent;

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!HidesFrames) return;
        var placed = SceneLayout.Place(session);
        foreach (var key in Keys) CanvasRenderer.Frame(canvas, session, camera, placed, key, CanvasRenderer.ThinLine, false);
        var a = camera.ToView(Math.Min(fromX, toX), Math.Min(fromY, toY));
        var b = camera.ToView(Math.Max(fromX, toX), Math.Max(fromY, toY));
        var rect = new SKRect(a.X, a.Y, b.X, b.Y);
        using var fill = new SKPaint { Color = Palette.Frame.WithAlpha(26) };
        canvas.DrawRect(rect, fill);
        CanvasRenderer.Outline(canvas, rect, CanvasRenderer.ThinLine);
    }
}

using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// Move in Logic: a screen taken by its name and put elsewhere on the map (05-084), as a frame in Figma. The screen stays
// until the release, a pale one shows where it will stand. Near the line of another screen it takes that line; Alt lets
// it go freely.
public sealed class MoveScreenTool : ICanvasTool
{
    private const double Snap = 8;  // view pixels
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly ScreenView screen;
    private readonly IReadOnlyList<ScreenPlace> others;
    private readonly ScreenPlace start;
    private readonly double fromX, fromY;
    private readonly (double X, double Y) grabbed;
    private bool moved;

    // Where it stands when let go now
    public ScreenPlace Place { get; private set; }

    public MoveScreenTool(EditorSession session, Camera camera, string key, double x, double y)
    {
        this.session = session;
        screens = session.Screens;
        screen = session.Screen(key);
        start = Place = session.Places[key];
        others = [.. session.Places.Where(pair => pair.Key != key).Select(pair => pair.Value)];
        (fromX, fromY) = (x, y);
        grabbed = camera.ToWorld(x, y);
    }

    public bool ScrollsAtEdge => true;
    public bool IsCurrent => session.CanLink && ReferenceEquals(screens, session.Screens);

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        if (!moved && Math.Abs(x - fromX) < MoveResizeTool.Threshold && Math.Abs(y - fromY) < MoveResizeTool.Threshold) return false;
        moved = true;
        var (wx, wy) = camera.ToWorld(x, y);
        double near = Snap / camera.Scale;
        int Line(double at, Func<ScreenPlace, int> side)
        {
            var lines = alt ? [] : others.Select(side).Where(line => Math.Abs(line - at) <= near).ToList();
            return lines.Count > 0 ? lines.MinBy(line => Math.Abs(line - at)) : (int)Math.Round(at);
        }
        Place = ScreenMap.Free(others, new(Line(start.X + wx - grabbed.X, place => place.X), Line(start.Y + wy - grabbed.Y, place => place.Y)), session.Size);
        return true;
    }

    public void Commit()
    {
        if (moved && IsCurrent) session.PlaceScreen(screen.Key, Place);
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!moved || !IsCurrent) return;
        var at = camera.ToView(Place.X, Place.Y);
        var rect = SKRect.Create(at.X, at.Y, (float)(session.Size.Width * camera.Scale), (float)(session.Size.Height * camera.Scale));
        using var pale = new SKPaint { Color = SKColors.White.WithAlpha(150) };
        canvas.SaveLayer(rect, pale);
        canvas.Translate(at.X, at.Y);
        canvas.Scale((float)camera.Scale);
        CanvasRenderer.DrawScreen(canvas, session, screen, session.Size);
        canvas.Restore();
        CanvasRenderer.Outline(canvas, rect, CanvasRenderer.FrameLine);
    }

    public void Dispose() { }
}

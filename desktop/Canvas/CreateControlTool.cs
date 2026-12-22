using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// Button, Label, Shape or Slider drawn on a screen: a drag gives the rect, a click the kind's usual size.
public sealed class CreateControlTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly string kind, screen;
    private readonly double viewX, viewY, fromX, fromY;  // the press: in the view and on the screen

    public PixelRect Rect { get; private set; }

    private CreateControlTool(EditorSession session, string kind, (ScreenView Screen, double X, double Y) at, double x, double y)
    {
        this.session = session;
        this.kind = kind;
        screens = session.Screens;
        screen = at.Screen.Key;
        (viewX, viewY) = (x, y);
        (fromX, fromY) = (at.X, at.Y);
        Rect = RectFor(session.Size, kind, fromX, fromY, fromX, fromY, click: true);
    }

    // Null outside the screens
    public static CreateControlTool? Begin(EditorSession session, Camera camera, string kind, double x, double y)
    {
        if (!session.CanEdit || SceneLayout.Hit(session, camera, x, y) is not { } at) return null;
        if (session.ActiveScreen != at.Screen.Key) session.ShowScreen(at.Screen.Key);
        return new(session, kind, at, x, y);
    }

    public bool IsCurrent => session.CanEdit && session.ActiveScreen == screen && ReferenceEquals(screens, session.Screens);

    // A control is placed once, as in Figma; another one needs a new choice of the creation tool.
    public bool ReturnToMoveOnFinish => true;

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        var (worldX, worldY) = camera.ToWorld(x, y);
        var page = Page();
        bool click = Math.Sqrt((x - viewX) * (x - viewX) + (y - viewY) * (y - viewY)) < MoveResizeTool.Threshold;
        Rect = RectFor(session.Size, kind, fromX, fromY, worldX - page.X, worldY - page.Y, click);
        return true;
    }

    public void Commit()
    {
        if (IsCurrent) session.AddLayer(kind, Rect);
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!IsCurrent) return;
        var page = Page();
        var first = camera.ToView(page.X + Rect.X, page.Y + Rect.Y);
        var last = camera.ToView(page.X + Rect.Right, page.Y + Rect.Bottom);
        using var pen = new SKPaint { Color = Palette.Accent, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
        canvas.DrawRect(new SKRect(first.X, first.Y, last.X, last.Y), pen);
    }

    public void Dispose() { }

    private Placed Page() => SceneLayout.Place(session).First(p => p.Screen.Key == screen);

    // Whole panel pixels inside the panel, from any corner to the opposite one
    public static PixelRect RectFor(PanelSize size, string kind, double fromX, double fromY, double toX, double toY, bool click)
    {
        static int Round(double n) => (int)Math.Round(n, MidpointRounding.AwayFromZero);
        int x = Math.Clamp(Round(click ? fromX : Math.Min(fromX, toX)), 0, size.Width - 1);
        int y = Math.Clamp(Round(click ? fromY : Math.Min(fromY, toY)), 0, size.Height - 1);
        var usual = ControlCatalog.Get(kind);
        (int width, int height) = (usual.Width, usual.Height);
        if (click)
        {
            x = Math.Min(x, Math.Max(0, size.Width - width));
            y = Math.Min(y, Math.Max(0, size.Height - height));
        }
        else
        {
            width = Math.Max(1, Round(Math.Max(fromX, toX)) - x);
            height = Math.Max(1, Round(Math.Max(fromY, toY)) - y);
        }
        return new(x, y, Math.Min(width, size.Width - x), Math.Min(height, size.Height - y));
    }
}

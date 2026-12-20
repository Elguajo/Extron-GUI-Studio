using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// The Link tool in Logic: an arrow from a button to a page or popup. Released elsewhere it adds nothing.
public sealed class DrawLinkTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly string source;
    private Camera camera;
    private double toX, toY;

    private DrawLinkTool(EditorSession session, Camera camera, string source, double x, double y)
    {
        this.session = session;
        this.camera = camera;
        this.source = source;
        screens = session.Screens;
        (toX, toY) = (x, y);
    }

    // Null when the press is not on a button; the button becomes the selection
    public static DrawLinkTool? Begin(EditorSession session, Camera camera, double x, double y)
    {
        if (session.Trying || session.Mode != EditorMode.Logic || SceneLayout.Hit(session, camera, x, y) is not { } at ||
            EditorSession.HitTest(at.Screen, at.X, at.Y) is not { } key || !ControlCatalog.RunsLinks(session.Layer(key)?.Kind)) return null;
        session.Select(key);
        return new(session, camera, key, x, y);
    }

    public bool IsCurrent => session.Mode == EditorMode.Logic && !session.Trying && ReferenceEquals(screens, session.Screens);

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        this.camera = camera;
        (toX, toY) = (x, y);
        return true;
    }

    public void Commit()
    {
        if (IsCurrent && SceneLayout.Hit(session, camera, toX, toY) is { } target && target.Screen.Kind != ScreenKind.Offline)
            session.CreateLink(source, target.Screen.Key);
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!IsCurrent || session.Layer(source) is not { } layer) return;
        var owner = SceneLayout.Place(session).First(p => p.Screen.Key == session.OwnerOf(source)!.Key);
        var start = camera.ToView(owner.X + layer.X + layer.Width / 2.0, owner.Y + layer.Y + layer.Height / 2.0);
        using var pen = new SKPaint { Color = Palette.Accent, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
        canvas.DrawLine(start.X, start.Y, (float)toX, (float)toY, pen);
    }

    public void Dispose() { }
}

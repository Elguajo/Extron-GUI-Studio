using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// The Link tool in Logic: an arrow from a button to a page or popup, from every selected button when it starts at one of
// them (05-084). Released outside the screens it is a loose end, over the button itself nothing. The tool stays selected
// between arrows, as in FigJam (05-017).
public sealed class DrawLinkTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly string source;
    private readonly IReadOnlyList<string> sources;
    private Camera camera;
    private double toX, toY;

    private DrawLinkTool(EditorSession session, Camera camera, string source, double x, double y)
    {
        this.session = session;
        this.camera = camera;
        this.source = source;
        sources = session.LinkSources;
        screens = session.Screens;
        (toX, toY) = (x, y);
    }

    // Null when the press is not on a button; the button becomes the selection
    public static DrawLinkTool? Begin(EditorSession session, Camera camera, double x, double y)
    {
        if (session.Trying || session.Mode != EditorMode.Logic || SceneLayout.Hit(session, camera, x, y) is not { } at ||
            EditorSession.HitTest(at.Screen, at.X, at.Y) is not { } key || !ControlCatalog.RunsLinks(session.Layer(key)?.Kind)) return null;
        if (session.LinkSources.Contains(key)) session.SelectMany(session.Selected, key);
        else session.Select(key);
        return new(session, camera, key, x, y);
    }

    public bool ScrollsAtEdge => true;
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
        if (IsCurrent && LinkCurves.TargetAt(session, camera, source, toX, toY) is { } target) session.CreateLinks(sources, target);
    }

    public IReadOnlyList<string> LooseEnds => IsCurrent && SceneLayout.Hit(session, camera, toX, toY) is null ? sources : [];

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (IsCurrent) LinkCurves.DrawPulled(canvas, session, camera, source, toX, toY, sources);
    }

    public void Dispose() { }
}

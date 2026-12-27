using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// Move in Logic: a link's arrow taken by its end and let go on another page or popup, as FigJam's connectors (05-017).
// Anywhere else it goes back: a link always has both ends. A click there selects the arrow, as one on its line (05-084).
public sealed class RetargetLinkTool : ICanvasTool
{
    private const double ClickReach = 3;
    private readonly EditorSession session;
    private readonly IReadOnlyList<ScreenView> screens;
    private readonly VisualLink link;
    private readonly double fromX, fromY;
    private Camera camera;
    private double toX, toY;
    private bool moved;

    public string PulledLink => link.Key;
    public bool ScrollsAtEdge => true;

    private RetargetLinkTool(EditorSession session, Camera camera, VisualLink link, double x, double y)
    {
        this.session = session;
        this.camera = camera;
        this.link = link;
        screens = session.Screens;
        (fromX, fromY) = (toX, toY) = (x, y);
    }

    // Null when no arrow is under the press; the link becomes the selection
    public static RetargetLinkTool? Begin(EditorSession session, Camera camera, double x, double y)
    {
        if (LinkCurves.EndAt(session, camera, x, y) is not { } key) return null;
        var link = session.Document.Behavior!.Links.First(l => l.Key == key);
        session.SelectLink(key);
        return new(session, camera, link, x, y);
    }

    public bool IsCurrent => session.Mode == EditorMode.Logic && !session.Trying && ReferenceEquals(screens, session.Screens);

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        this.camera = camera;
        (toX, toY) = (x, y);
        moved |= Math.Abs(x - fromX) > ClickReach || Math.Abs(y - fromY) > ClickReach;
        return moved;
    }

    public void Commit()
    {
        if (moved && IsCurrent && LinkCurves.TargetAt(session, camera, link.Source, toX, toY) is { } target)
            session.RetargetLink(link.Key, target);
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (IsCurrent) LinkCurves.DrawPulled(canvas, session, camera, link.Source, toX, toY);
    }

    public void Dispose() { }
}

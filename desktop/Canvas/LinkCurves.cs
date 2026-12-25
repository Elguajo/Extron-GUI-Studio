using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// Logic: one blue curve per link, as Figma's prototype connections (stage.js computeArcs, arc): out of the side of the
// button facing the screen it opens, into that screen's ring; a white dot at the button, an arrow at the end. The end
// can be pulled to another screen (05-017), so the same curve is drawn, found under the mouse and shown while pulled.
public static class LinkCurves
{
    // Held: its end is at the pointer. Close to the button it bends less, or it would turn into a loop.
    private readonly record struct Curve(SKPoint Start, SKPoint StartDir, SKPoint End, SKPoint EndDir, bool Held = false)
    {
        private float Length => SKPoint.Distance(Start, End);
        private float K => Held ? Math.Min(Math.Max(60, 0.42f * Length), Math.Max(Math.Abs(End.X - Start.X), 0.42f * Length) / 2)
            : Math.Max(60, 0.42f * Length);
        public SKPoint C1 => new(Start.X + StartDir.X * K, Start.Y + StartDir.Y * K);
        public SKPoint C2 => new(End.X + EndDir.X * K, End.Y + EndDir.Y * K);
        public SKPoint Head => new(End.X + EndDir.X * 5, End.Y + EndDir.Y * 5);  // the middle of the arrow
    }

    private const float EndReach = 10;  // view pixels round the arrow's middle

    // The link whose arrow is under the point. Of several the selected button's own is first, then the nearest one,
    // then the one drawn on top.
    public static string? EndAt(EditorSession session, Camera camera, double x, double y)
    {
        if (session.Trying || session.Mode != EditorMode.Logic || session.Document.Behavior is not { } graph) return null;
        var placed = SceneLayout.Place(session);
        var at = new SKPoint((float)x, (float)y);
        return graph.Links
            .Select((link, i) => (link, i, away: Between(session, camera, placed, link.Source, link.Target) is { } curve
                ? SKPoint.Distance(curve.Head, at) : float.MaxValue))
            .Where(item => item.away <= EndReach)
            .OrderByDescending(item => session.Selection == item.link.Source).ThenBy(item => item.away).ThenByDescending(item => item.i)
            .Select(item => item.link.Key).FirstOrDefault();
    }

    // The page or popup an arrow from this button gets when let go here. Not over the button itself: that was a click.
    public static string? TargetAt(EditorSession session, Camera camera, string source, double x, double y) =>
        SceneLayout.Hit(session, camera, x, y) is { } at && at.Screen.Kind != ScreenKind.Offline &&
        EditorSession.HitTest(at.Screen, at.X, at.Y) != source ? at.Screen.Key : null;

    internal static void Draw(SKCanvas canvas, EditorSession session, Camera camera, IReadOnlyList<Placed> placed, string? hot, string? pulled)
    {
        foreach (var link in session.Document.Behavior?.Links ?? [])
            if (link.Key != pulled && Between(session, camera, placed, link.Source, link.Target) is { } curve)
                Draw(canvas, curve, session.Selection == link.Source, link.Key == hot);
    }

    // An arrow in the hand always ends at the pointer, so a screen on the way does not hold it (05-082). The screen that
    // gets it when let go here is lit.
    internal static void DrawPulled(SKCanvas canvas, EditorSession session, Camera camera, string source, double x, double y)
    {
        var placed = SceneLayout.Place(session);
        if (TargetAt(session, camera, source, x, y) is { } target)
        {
            var screen = Frame(session, camera, placed.First(p => p.Screen.Key == target));
            using var light = new SKPaint { Color = Palette.Accent.WithAlpha(0x29) };
            canvas.DrawRect(CanvasRenderer.Inflate(screen, -Reach), light);
            using var edge = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 2.5f, IsAntialias = true };
            canvas.DrawRect(screen, edge);
        }
        if (ToPoint(session, camera, placed, source, new((float)x, (float)y)) is { } curve) Draw(canvas, curve, true, false);
    }

    private const float Reach = 10;  // from a screen to the ring its arrows end on

    private static SKRect Frame(EditorSession session, Camera camera, Placed page)
    {
        var a = camera.ToView(page.X, page.Y);
        var b = camera.ToView(page.X + session.Size.Width, page.Y + session.Size.Height);
        return CanvasRenderer.Inflate(new(a.X, a.Y, b.X, b.Y), Reach);
    }

    private static Curve? Between(EditorSession session, Camera camera, IReadOnlyList<Placed> placed, string source, string target)
    {
        if (placed.FirstOrDefault(p => p.Screen.Key == target) is not { } page ||
            CanvasRenderer.LayerRect(session, camera, placed, source) is not { } button || session.Layer(source) is { Hidden: true }) return null;
        var screen = Frame(session, camera, page);
        var (start, dir) = Out(button, screen.MidX);
        var (end, endDir) = Ring(screen, start);
        return new(start, dir, end, endDir);
    }

    private static Curve? ToPoint(EditorSession session, Camera camera, IReadOnlyList<Placed> placed, string source, SKPoint at)
    {
        if (CanvasRenderer.LayerRect(session, camera, placed, source) is not { } button) return null;
        var (start, dir) = Out(button, at.X);
        return new(start, dir, at, new(-dir.X, 0), Held: true);
    }

    private static (SKPoint Start, SKPoint Dir) Out(SKRect button, float toward)
    {
        bool right = toward >= button.MidX;
        return (new(right ? button.Right + 8 : button.Left - 8, button.MidY), new(right ? 1 : -1, 0));
    }

    private static void Draw(SKCanvas canvas, Curve curve, bool on, bool hot)
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(curve.Start);
        builder.CubicTo(curve.C1, curve.C2, curve.End);
        using var path = builder.Detach();
        using var line = new SKPaint { Color = Palette.Accent.WithAlpha(on || hot ? (byte)255 : (byte)204), IsStroke = true, StrokeWidth = on || hot ? 2.5f : 1.75f, IsAntialias = true };
        if (CanvasRenderer.HaloUnder(line) is { } halo) using (halo) canvas.DrawPath(path, halo);
        canvas.DrawPath(path, line);
        // The arrow along the curve's last part
        var end = curve.End;
        float angle = MathF.Atan2(end.Y - curve.C2.Y, end.X - curve.C2.X), al = on || hot ? 12 : 10;
        using var tip = new SKPathBuilder();
        tip.MoveTo(end);
        tip.LineTo(end.X - al * MathF.Cos(angle - 0.5f), end.Y - al * MathF.Sin(angle - 0.5f));
        tip.LineTo(end.X - al * MathF.Cos(angle + 0.5f), end.Y - al * MathF.Sin(angle + 0.5f));
        tip.Close();
        using var head = tip.Detach();
        using var arrow = new SKPaint { Color = line.Color, IsAntialias = true };
        canvas.DrawPath(head, arrow);
        using var dot = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var dotLine = new SKPaint { Color = line.Color, IsStroke = true, StrokeWidth = 1.5f, IsAntialias = true };
        void Dot(SKPoint at, float r) { canvas.DrawCircle(at, r, dot); canvas.DrawCircle(at, r, dotLine); }
        Dot(curve.Start, on ? 4.5f : 3.5f);
        if (hot) Dot(curve.Head, 5.5f);  // FigJam's dot: this end can be taken
    }

    // Where a ray from the screen's middle toward a point leaves the frame, never straight from above (the name is
    // there): at least 40° to the side, as stage.js ring does; the curve comes in square to that edge.
    private static (SKPoint Point, SKPoint Dir) Ring(SKRect screen, SKPoint toward)
    {
        var c = new SKPoint(screen.MidX, screen.MidY);
        double up = -Math.PI / 2, a = Math.Atan2(toward.Y - c.Y, toward.X - c.X);
        if (Math.Abs(a - up) < 0.7) a = up + (a <= up ? -0.7 : 0.7);
        double dx = Math.Cos(a), dy = Math.Sin(a), hw = screen.Width / 2, hh = screen.Height / 2;
        double k = Math.Min(hw / Math.Max(Math.Abs(dx), 1e-6), hh / Math.Max(Math.Abs(dy), 1e-6));
        var p = new SKPoint((float)(c.X + dx * k), (float)(c.Y + dy * k));
        var dir = Math.Abs(dx) * hh > Math.Abs(dy) * hw ? new SKPoint(Math.Sign(dx), 0) : new SKPoint(0, Math.Sign(dy));
        return (p, dir);
    }
}

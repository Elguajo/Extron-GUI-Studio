using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// What the outline view shows besides the lines of the visible layers, as Figma's two options.
// Hidden: the hidden layers too, dashed. Bounds: the whole place of a layer whose form does not fill it.
public sealed record OutlineLook(bool Hidden = false, bool Bounds = false);

// One line of a layer in the panel's pixels. Soft: not its form but its inner edge or its place.
internal readonly record struct Contour(SKRect Rect, float Radius = 0, bool Ellipse = false, bool Soft = false)
{
    // How far a point is from the line, on either side
    public float Distance(float x, float y)
    {
        float a = Rect.Width / 2, b = Rect.Height / 2, dx = Math.Abs(x - Rect.MidX), dy = Math.Abs(y - Rect.MidY);
        if (Ellipse && a > 0 && b > 0)
        {
            float k = MathF.Sqrt(dx * dx / (a * a) + dy * dy / (b * b)), slope = MathF.Sqrt(dx * dx / (a * a * a * a) + dy * dy / (b * b * b * b));
            return slope == 0 ? Math.Min(a, b) : Math.Abs(k * (k - 1) / slope);
        }
        float r = Math.Clamp(Radius, 0, Math.Min(a, b)), qx = dx - a + r, qy = dy - b + r;
        float outside = MathF.Sqrt(Math.Max(qx, 0) * Math.Max(qx, 0) + Math.Max(qy, 0) * Math.Max(qy, 0));
        return Math.Abs(outside + Math.Min(Math.Max(qx, qy), 0) - r);
    }
}

// Design without fills (05-105, 05-117): the form of every layer in lines, its text in contours, so that a transparent
// or a covered one is seen, and taken by its line. A way to look and no edit. Drawn straight to the canvas, past the
// recorded pictures, so neither view can show what was kept for the other.
internal static class OutlineView
{
    // How near to a line the mouse takes it, in pixels of the window
    private const double Reach = 4;

    public static bool Works(EditorSession session) => session.Mode == EditorMode.Design && !session.Trying;

    // In the panel pixels of the current matrix and not cut to the page: what stands out of it is seen as well.
    // pixels: of the screen in one of the window.
    public static void DrawScreen(SKCanvas canvas, EditorSession session, ScreenView screen, CanvasRenderer.DragPreview? drag, float pixels, OutlineLook look)
    {
        using var pen = new Pen(pixels);
        bool from = drag is not null && ReferenceEquals(drag.Screen, screen);
        foreach (var layer in screen.Layers)
            if (!from || drag!.Copies || !drag.Moves(layer.Key)) Draw(canvas, session, layer, layer.Rect, pen, look);
        if (drag is { InGap: false } && ReferenceEquals(drag.Target, screen)) DrawMoving(canvas, session, drag, pen, look);
    }

    public static void DrawMoving(SKCanvas canvas, EditorSession session, CanvasRenderer.DragPreview drag, float pixels, OutlineLook look)
    {
        using var pen = new Pen(pixels);
        DrawMoving(canvas, session, drag, pen, look);
    }

    private static void DrawMoving(SKCanvas canvas, EditorSession session, CanvasRenderer.DragPreview drag, Pen pen, OutlineLook look)
    {
        foreach (var layer in drag.Screen.Layers)
            if (drag.Moves(layer.Key)) Draw(canvas, session, layer, drag.RectOf(layer), pen, look);
    }

    private static void Draw(SKCanvas canvas, EditorSession session, LayerView layer, PixelRect rect, Pen pen, OutlineLook look)
    {
        if (layer.Hidden && !look.Hidden) return;
        foreach (var contour in LayerPainters.Contours(session, layer, rect, look.Bounds)) Draw(canvas, contour, layer.Hidden ? pen.Dashed : contour.Soft ? pen.Soft : pen.Line);
        LayerPainters.TextOf(session, layer)?.DrawContour(canvas, LayerPainters.Place(rect), layer.Hidden ? pen.Soft : pen.Line);
    }

    // One line of whole pixels of the screen at any zoom, inside the form, so neighbours do not share it
    private static void Draw(SKCanvas canvas, Contour contour, SKPaint line)
    {
        var matrix = canvas.TotalMatrix;
        var edge = matrix.MapRect(contour.Rect);
        float half = line.StrokeWidth / 2;
        edge = new(MathF.Round(edge.Left) + half, MathF.Round(edge.Top) + half, MathF.Round(edge.Right) - half, MathF.Round(edge.Bottom) - half);
        // Seen from far away it is a point or a line, not a turned over rectangle
        edge = new(edge.Left, edge.Top, Math.Max(edge.Left, edge.Right), Math.Max(edge.Top, edge.Bottom));
        canvas.Save();
        canvas.ResetMatrix();
        if (contour.Ellipse) canvas.DrawOval(edge, line); else canvas.DrawRoundRect(edge, contour.Radius * matrix.ScaleX, contour.Radius * matrix.ScaleX, line);
        canvas.Restore();
    }

    // What the mouse takes: the layer whose line is nearest, the front one of two in one place. Away from every line it is
    // the smallest one around the point, so a button under a larger shape is reached without the list.
    public static (ScreenView Screen, string Key)? PickAt(EditorSession session, Camera camera, double x, double y, OutlineLook look)
    {
        var (wx, wy) = camera.ToWorld(x, y);
        double reach = Reach / camera.Scale, nearest = reach, smallest = double.MaxValue;
        (ScreenView, string)? line = null, around = null;
        foreach (var place in SceneLayout.Place(session))
        {
            double px = wx - place.X, py = wy - place.Y;
            foreach (var layer in place.Screen.Layers)
            {
                if (layer.Locked || layer.Hidden && !look.Hidden) continue;
                var rect = layer.Rect;
                if (px < rect.X - reach || py < rect.Y - reach || px > rect.Right + reach || py > rect.Bottom + reach) continue;
                foreach (var contour in LayerPainters.Contours(session, layer, rect, look.Bounds))
                    if (contour.Distance((float)px, (float)py) is var far && far <= nearest) (nearest, line) = (far, (place.Screen, layer.Key));
                if (layer.Contains(px, py) && rect.Width * rect.Height <= smallest) (smallest, around) = (rect.Width * rect.Height, (place.Screen, layer.Key));
            }
        }
        return line ?? around;
    }

    // The lines of one drawing. Dashed: a hidden layer
    private sealed class Pen : IDisposable
    {
        public SKPaint Line { get; }
        public SKPaint Soft { get; }
        public SKPaint Dashed { get; }

        public Pen(float pixels)
        {
            float width = Math.Max(1, MathF.Round(CanvasRenderer.ThinLine * pixels));
            SKPaint Of(SKColor color) => new() { Color = color, IsStroke = true, IsAntialias = true, StrokeWidth = width };
            (Line, Soft, Dashed) = (Of(Palette.NameOther), Of(Palette.NameOther.WithAlpha(110)), Of(Palette.NameOther));
            Dashed.PathEffect = SKPathEffect.CreateDash([4 * width, 3 * width], 0);
        }

        public void Dispose()
        {
            Line.Dispose();
            Soft.Dispose();
            Dashed.PathEffect?.Dispose();
            Dashed.Dispose();
        }
    }
}
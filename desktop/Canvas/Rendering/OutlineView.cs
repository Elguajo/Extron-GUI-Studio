using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// Design without fills, pictures and text (05-105): the edge of every layer, so that a transparent or a covered one is seen.
// It is a way to look and changes nothing: hidden layers stay hidden, a click takes the same layer as before. Drawn
// straight to the canvas, past the recorded pictures, so neither view can show what was kept for the other.
internal static class OutlineView
{
    // Clipped to the page by the caller, in the panel pixels of the current matrix. pixels: of the screen in one of the window.
    public static void DrawScreen(SKCanvas canvas, ScreenView screen, CanvasSize size, CanvasRenderer.DragPreview? drag, float pixels)
    {
        using var page = new SKPaint { Color = Palette.Ring };
        canvas.DrawRect(0, 0, size.Width, size.Height, page);
        using var line = Line(pixels);
        bool from = drag is not null && ReferenceEquals(drag.Screen, screen);
        foreach (var layer in screen.Layers)
            if (!from || drag!.Copies || !drag.Moves(layer.Key)) Draw(canvas, layer, layer.Rect, line);
        if (drag is { InGap: false } && ReferenceEquals(drag.Target, screen)) DrawMoving(canvas, drag, line);
    }

    public static void DrawMoving(SKCanvas canvas, CanvasRenderer.DragPreview drag, float pixels)
    {
        using var line = Line(pixels);
        DrawMoving(canvas, drag, line);
    }

    private static void DrawMoving(SKCanvas canvas, CanvasRenderer.DragPreview drag, SKPaint line)
    {
        foreach (var layer in drag.Screen.Layers)
            if (drag.Moves(layer.Key)) Draw(canvas, layer, drag.RectOf(layer), line);
    }

    private static SKPaint Line(float pixels) => new()
    {
        Color = Palette.NameOther, IsStroke = true, IsAntialias = true, StrokeWidth = Math.Max(1, MathF.Round(CanvasRenderer.ThinLine * pixels))
    };

    // One line of whole pixels of the screen at any zoom, inside the layer, so a page's own edge does not cut it off
    private static void Draw(SKCanvas canvas, LayerView layer, PixelRect rect, SKPaint line)
    {
        if (layer.Hidden) return;
        var matrix = canvas.TotalMatrix;
        var edge = matrix.MapRect(SKRect.Create((float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height));
        float half = line.StrokeWidth / 2;
        edge = new(MathF.Round(edge.Left) + half, MathF.Round(edge.Top) + half, MathF.Round(edge.Right) - half, MathF.Round(edge.Bottom) - half);
        // Seen from far away it is a point or a line, not a turned over rectangle
        edge = new(edge.Left, edge.Top, Math.Max(edge.Left, edge.Right), Math.Max(edge.Top, edge.Bottom));
        var (radius, ellipse) = LayerPainters.Corners(layer);
        canvas.Save();
        canvas.ResetMatrix();
        if (ellipse) canvas.DrawOval(edge, line); else canvas.DrawRoundRect(edge, radius * matrix.ScaleX, radius * matrix.ScaleX, line);
        canvas.Restore();
    }
}

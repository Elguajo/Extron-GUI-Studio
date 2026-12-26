using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// The points on the corners of the selection (05-060). They grow with the zoom and as the mouse comes near.
public static class FramePoints
{
    public const double Reach = 24;  // from here on the point feels the mouse, in view pixels
    private const double Held = 6, Growth = .5, Least = 5;

    // side: the shorter side of the layer's frame. distance: from the mouse to the corner. All in view pixels.
    // A small layer keeps smaller points, so that they do not cover it.
    public static double Size(double scale, double side, double distance)
    {
        double size = Math.Min(Math.Clamp(11 * Math.Sqrt(scale), 9, 13), Math.Max(Least, side / 3));
        return size * (1 + Growth * Math.Clamp((Reach - distance) / (Reach - Held), 0, 1));
    }

    // Whether the mouse makes a point of the selection larger, so that its next move needs a repaint
    public static bool Near(EditorSession session, Camera camera, double x, double y)
    {
        if (!session.CanEdit || session.SelectionLocked ||
            CanvasRenderer.SelectionRect(session, camera, SceneLayout.Place(session)) is not { } r) return false;
        // The points stand on the marked ones, anywhere inside (05-106)
        if (session.Marked.Count > 0) return CanvasRenderer.Inflate(r, (float)Reach).Contains((float)x, (float)y);

        // On each axis the closer edge gives the corresponding coordinate of the nearest corner.
        var at = new SKPoint((float)x, (float)y);
        var corner = new SKPoint(at.X < r.MidX ? r.Left : r.Right, at.Y < r.MidY ? r.Top : r.Bottom);
        return SKPoint.Distance(corner, at) < Reach;
    }

    internal static void Draw(SKCanvas canvas, SKRect r, double scale, SKPoint? pointer)
    {
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var edge = new SKPaint { Color = Palette.Frame, IsAntialias = true };
        ReadOnlySpan<SKPoint> corners = [new(r.Left, r.Top), new(r.Right, r.Top), new(r.Right, r.Bottom), new(r.Left, r.Bottom)];
        foreach (var corner in corners)
        {
            float size = (float)Size(scale, Math.Min(r.Width, r.Height), pointer is { } at ? SKPoint.Distance(corner, at) : Reach);
            var point = SKRect.Create(corner.X - size / 2, corner.Y - size / 2, size, size);
            canvas.DrawRoundRect(point, 2, 2, edge);
            canvas.DrawRoundRect(CanvasRenderer.Inflate(point, -1.5f), 1, 1, white);
        }
    }
}

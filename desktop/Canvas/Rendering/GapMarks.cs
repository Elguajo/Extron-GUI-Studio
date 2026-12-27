using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// Two equal gaps while a layer is dragged: a line across each, a tick at both ends and the length in pixels. The ticks
// and the number keep their size at any zoom.
internal static class GapMarks
{
    public static void Draw(SKCanvas canvas, Camera camera, Placed target, EqualGaps gaps, bool horizontal, SKPaint pen)
    {
        using var font = new SKFont(SKTypeface.Default, 11);
        using var text = new SKPaint { Color = SKColors.White, IsAntialias = true };
        var tick = horizontal ? new SKPoint(0, 4) : new SKPoint(4, 0);
        var span = (float)(gaps.Length * camera.Scale);
        var step = horizontal ? new SKPoint(span, 0) : new SKPoint(0, span);
        var label = Pixels.Text(gaps.Length);
        float width = font.MeasureText(label) + 8;
        Mark(gaps.First);
        Mark(gaps.Second);

        void Mark(double start)
        {
            var a = camera.ToView(target.X + (horizontal ? start : gaps.Cross), target.Y + (horizontal ? gaps.Cross : start));
            var b = a + step;
            canvas.DrawLine(a, b, pen);
            canvas.DrawLine(a - tick, a + tick, pen);
            canvas.DrawLine(b - tick, b + tick, pen);
            float x = (a.X + b.X) / 2 + (horizontal ? 0 : 19);
            float y = (a.Y + b.Y) / 2 - (horizontal ? 14 : 0);
            canvas.DrawRoundRect(SKRect.Create(x - width / 2, y - 8, width, 16), 3, 3, pen);
            canvas.DrawText(label, x, y + 4, SKTextAlign.Center, font, text);
        }
    }
}

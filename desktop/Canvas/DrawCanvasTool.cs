using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// A new project's canvas drawn on the empty field, as a frame in Figma (05-054): any size in whole pixels. Shift keeps it
// square, Alt draws it from its middle. A click draws nothing: there is no usual size, the touch panels are the presets.
public sealed class DrawCanvasTool : ICanvasTool
{
    private readonly EditorSession session;
    private readonly string name;
    private readonly double viewX, viewY, fromX, fromY;
    private double toX, toY;
    private bool active;

    // Where it lies on the field; null while the pointer is where it went down, as for a control
    public PixelRect? Rect { get; private set; }
    // The canvas was made, there
    public PixelRect? Made { get; private set; }

    public DrawCanvasTool(EditorSession session, Camera camera, double x, double y, string name)
    {
        this.session = session;
        this.name = name;
        (viewX, viewY) = (x, y);
        (fromX, fromY) = (toX, toY) = camera.ToWorld(x, y);
    }

    public bool IsCurrent => session.Blank;

    public bool Update(Camera camera, double x, double y, bool shift, bool alt)
    {
        if (!IsCurrent) return false;
        active = Math.Abs(x - viewX) >= MoveResizeTool.Threshold || Math.Abs(y - viewY) >= MoveResizeTool.Threshold;
        (toX, toY) = camera.ToWorld(x, y);
        return ModifiersChanged(camera, shift, alt);
    }

    public bool ModifiersChanged(Camera camera, bool shift, bool alt)
    {
        var before = Rect;
        Rect = active ? RectFor(fromX, fromY, toX, toY, shift, alt) : null;
        return Rect != before;
    }

    public void Commit()
    {
        if (!IsCurrent || Rect is not { } rect) return;
        session.ChooseCanvas(new((int)rect.Width, (int)rect.Height), name);
        Made = rect;
    }

    // The corner pressed stays, or the middle does
    public static PixelRect RectFor(double fromX, double fromY, double toX, double toY, bool square, bool middle)
    {
        double dx = toX - fromX, dy = toY - fromY;
        double width = Math.Abs(dx), height = Math.Abs(dy);
        if (square) width = height = Math.Max(width, height);
        if (middle) (width, height) = (width * 2, height * 2);
        int w = Whole(width), h = Whole(height);
        double x = middle ? fromX - w / 2.0 : dx < 0 ? fromX - w : fromX, y = middle ? fromY - h / 2.0 : dy < 0 ? fromY - h : fromY;
        return new((int)Math.Round(x), (int)Math.Round(y), w, h);

        static int Whole(double n) => (int)Math.Clamp(Math.Round(n, MidpointRounding.AwayFromZero), 1, Document.LargestCanvas);
    }

    public void DrawOver(SKCanvas canvas, Camera camera)
    {
        if (!IsCurrent || Rect is not { } rect) return;
        var first = camera.ToView(rect.X, rect.Y);
        var last = camera.ToView(rect.Right, rect.Bottom);
        var box = new SKRect(first.X, first.Y, last.X, last.Y);
        using var page = new SKPaint { Color = Palette.Page };
        canvas.DrawRect(box, page);
        using var line = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 1.5f, IsAntialias = true };
        canvas.DrawRect(box, line);
        // Figma's size under the frame
        string size = $"{rect.Width} × {rect.Height}";
        using var font = new SKFont(SKTypeface.Default, 11);
        float half = font.MeasureText(size) / 2 + 6;
        using var fill = new SKPaint { Color = Palette.Accent, IsAntialias = true };
        canvas.DrawRoundRect(new SKRect(box.MidX - half, box.Bottom + 8, box.MidX + half, box.Bottom + 26), 4, 4, fill);
        using var text = new SKPaint { Color = SKColors.White, IsAntialias = true };
        canvas.DrawText(size, box.MidX, box.Bottom + 21, SKTextAlign.Center, font, text);
    }

    public void Dispose() { }
}

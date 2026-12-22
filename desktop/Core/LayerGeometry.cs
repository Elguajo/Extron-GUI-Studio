namespace Extron.Studio.Core;

// A layer's place in whole panel pixels: GDL keeps a control's geometry as integers, so the editor never holds
// a fraction, whatever the zoom (05-003).
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

// Which part of the selection frame is held: four corners and four sides, as in Figma.
[Flags]
public enum Grip { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

// The six alignments of Figma's Design panel: three edges or centres on each axis (05-010).
public enum LayerAlign { Left, HorizontalCenter, Right, Top, VerticalCenter, Bottom }

// The canvas's move and resize as pure arithmetic over the rect the gesture started from, so a drag at any zoom
// lands on the same pixels as the same movement made in panel pixels. dx and dy are in panel pixels, not rounded.
public static class LayerGeometry
{
    // The smallest frame around several layers; null for none
    public static PixelRect? Bounds(IEnumerable<PixelRect> rects)
    {
        PixelRect? bounds = null;
        foreach (var rect in rects)
        {
            if (bounds is not { } b) { bounds = rect; continue; }
            int x = Math.Min(b.X, rect.X), y = Math.Min(b.Y, rect.Y);
            bounds = new PixelRect(x, y, Math.Max(b.Right, rect.Right) - x, Math.Max(b.Bottom, rect.Bottom) - y);
        }
        return bounds;
    }

    private static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);

    // A layer put against one side or the centre line of a frame; its size and the other axis stay. A centre that
    // falls between two pixels rounds as Move does, so the result is a whole panel pixel as GDL keeps it.
    public static PixelRect Align(PixelRect rect, PixelRect frame, LayerAlign align) => align switch
    {
        LayerAlign.Left => rect with { X = frame.X },
        LayerAlign.HorizontalCenter => rect with { X = Round(frame.X + (frame.Width - rect.Width) / 2.0) },
        LayerAlign.Right => rect with { X = frame.Right - rect.Width },
        LayerAlign.Top => rect with { Y = frame.Y },
        LayerAlign.VerticalCenter => rect with { Y = Round(frame.Y + (frame.Height - rect.Height) / 2.0) },
        LayerAlign.Bottom => rect with { Y = frame.Bottom - rect.Height },
        _ => throw new ArgumentOutOfRangeException(nameof(align))
    };

    // Shift keeps the move on one axis, the one the pointer went further along (Figma).
    public static PixelRect Move(PixelRect start, double dx, double dy, bool oneAxis = false)
    {
        if (oneAxis)
        {
            if (Math.Abs(dx) >= Math.Abs(dy)) dy = 0;
            else dx = 0;
        }
        return start with { X = Round(start.X + dx), Y = Round(start.Y + dy) };
    }

    // The held sides follow the pointer; the others stay. Alt (fromCenter) moves the opposite side the other way, so
    // the centre stays. Shift (keepRatio) keeps the start's proportions. Past the opposite side the size stops at
    // 1 px: unlike Figma the control does not flip, a GDL control has no mirror.
    public static PixelRect Resize(PixelRect start, Grip grip, double dx, double dy, bool keepRatio = false, bool fromCenter = false)
    {
        bool left = grip.HasFlag(Grip.Left), right = grip.HasFlag(Grip.Right);
        bool top = grip.HasFlag(Grip.Top), bottom = grip.HasFlag(Grip.Bottom);
        bool horizontal = left || right, vertical = top || bottom;
        int k = fromCenter ? 2 : 1;
        double width = start.Width + (right ? dx : left ? -dx : 0) * k;
        double height = start.Height + (bottom ? dy : top ? -dy : 0) * k;

        if (keepRatio && start.Width > 0 && start.Height > 0)
        {
            double ratio = (double)start.Width / start.Height;
            if (horizontal && vertical)
            {
                // A corner: the side that grew more (relative to its start) leads
                if (Math.Abs(width / start.Width - 1) >= Math.Abs(height / start.Height - 1)) height = width / ratio;
                else width = height * ratio;
            }
            else if (horizontal) height = width / ratio;
            else if (vertical) width = height * ratio;
        }

        int w = Math.Max(1, Round(width)), h = Math.Max(1, Round(height));
        double cx = start.X + start.Width / 2.0, cy = start.Y + start.Height / 2.0;
        int x, y;
        // A side that is held, or resized through the ratio while the other axis is held, grows from where it
        // makes sense: from the centre with Alt, from the opposite side otherwise, about the middle when only
        // the other axis is held (Shift on a side handle).
        if (fromCenter || (keepRatio && !horizontal)) x = Round(cx - w / 2.0);
        else x = left ? start.Right - w : start.X;
        if (fromCenter || (keepRatio && !vertical)) y = Round(cy - h / 2.0);
        else y = top ? start.Bottom - h : start.Y;
        return new PixelRect(x, y, w, h);
    }
}

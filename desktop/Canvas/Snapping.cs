using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// Local panel coordinates. Sides meet at any fraction; a centre snaps only where the layer lands on a whole pixel.
public readonly record struct EqualGaps(double First, double Second, double Length, double Cross);

public readonly record struct SnapGuides(double? X, double? Y, EqualGaps? Horizontal = null, EqualGaps? Vertical = null)
{
    public void Draw(SKCanvas canvas, Camera camera, Placed target)
    {
        if (this == default) return;
        using var pen = new SKPaint { Color = SKColor.Parse("#FF3765"), StrokeWidth = 1, IsAntialias = true };
        // The page supplies the alignment coordinate. The viewport supplies the extent in view DIPs.
        var viewport = canvas.LocalClipBounds;
        if (X is double x)
        {
            float vx = camera.ToView(target.X + x, target.Y).X;
            canvas.DrawLine(vx, viewport.Top, vx, viewport.Bottom, pen);
        }
        if (Y is double y)
        {
            float vy = camera.ToView(target.X, target.Y + y).Y;
            canvas.DrawLine(viewport.Left, vy, viewport.Right, vy, pen);
        }
        if (Horizontal is { } h) GapMarks.Draw(canvas, camera, target, h, horizontal: true, pen);
        if (Vertical is { } v) GapMarks.Draw(canvas, camera, target, v, horizontal: false, pen);
    }
}

public static class Snapping
{
    public const double Radius = 6;

    // Compare each anchor to the raw gesture, never to the previous snapped preview.
    public static (PixelRect Rect, SnapGuides Guides) Apply(PixelRect start, Grip grip, double dx, double dy,
        double scale, ScreenView screen, CanvasSize size, IReadOnlyCollection<string> moving, bool shift, bool alt, bool lockY = false,
        (LayerAxis Axis, IReadOnlyCollection<string> Keys)? row = null)
    {
        bool move = grip == Grip.None;
        var raw = move ? LayerGeometry.Move(start, dx, dy, shift) : LayerGeometry.Resize(start, grip, dx, dy, shift, alt);
        if (alt || raw == start) return (raw, default);
        bool left = grip.HasFlag(Grip.Left), top = grip.HasFlag(Grip.Top);
        bool horizontal = left || grip.HasFlag(Grip.Right), vertical = top || grip.HasFlag(Grip.Bottom);
        bool alongX = Math.Abs(dx) >= Math.Abs(dy);
        var x = new Axis(raw.X, raw.Width, move, left, scale, move ? !shift || alongX : horizontal);
        var y = new Axis(raw.Y, raw.Height, move, top, scale, move ? !lockY && (!shift || !alongX) : vertical);
        x.Consider(0, size.Width);
        y.Consider(0, size.Height);
        foreach (var layer in screen.Layers)
        {
            if (layer.Hidden) continue;
            // The others of an even row give way along it, but across it they stay and can be matched (05-106)
            if (row is { } beside && beside.Keys.Contains(layer.Key))
            {
                if (beside.Axis == LayerAxis.Horizontal) y.Consider(layer.Y, layer.Height);
                else x.Consider(layer.X, layer.Width);
                continue;
            }
            if (moving.Contains(layer.Key)) continue;
            x.Consider(layer.X, layer.Width);
            y.Consider(layer.Y, layer.Height);
            if (move && layer.Y < raw.Bottom && layer.Y + layer.Height > raw.Y) x.Neighbor(layer.X, layer.Width);
            if (move && layer.X < raw.Right && layer.X + layer.Width > raw.X) y.Neighbor(layer.Y, layer.Height);
        }
        if (move)
        {
            var horizontalGaps = x.Spacing(raw.Y + Math.Floor(raw.Height / 2));
            var verticalGaps = y.Spacing(raw.X + Math.Floor(raw.Width / 2));
            return (raw with { X = raw.X + x.Delta, Y = raw.Y + y.Delta }, new(x.Line, y.Line, horizontalGaps, verticalGaps));
        }

        // With constrained proportions only one side can drive the size. Keep the opposite corner fixed.
        if (!x.Line.HasValue && !y.Line.HasValue) return (raw, default);
        PixelRect result;
        if (shift)
        {
            bool useX = x.Line.HasValue && (!y.Line.HasValue || Math.Abs(x.Delta) <= Math.Abs(y.Delta));
            double sx = (raw.Width - start.Width) * (left ? -1 : 1) + x.Delta;
            double sy = (raw.Height - start.Height) * (top ? -1 : 1) + y.Delta;
            result = LayerGeometry.Resize(start, grip, useX ? sx : 0, useX ? 0 : sy, keepRatio: true);
        }
        else result = raw with
        {
            X = raw.X + (left ? x.Delta : 0), Y = raw.Y + (top ? y.Delta : 0),
            Width = raw.Width + (left ? -x.Delta : x.Delta), Height = raw.Height + (top ? -y.Delta : y.Delta)
        };
        return (result, new SnapGuides(On(x.Line, left ? result.X : result.Right), On(y.Line, top ? result.Y : result.Bottom)));
    }

    private static double? On(double? line, double side) => line is { } at && Pixels.Same(at, side) ? line : null;

    private struct Axis(double start, double length, bool move, bool leading, double scale, bool enabled)
    {
        public double? Line;
        public double Delta;

        // Keep only the two nearest non-overlapping intervals on each side.
        private (double A, double B)? before, after, previous, next;

        public void Neighbor(double origin, double extent)
        {
            if (!enabled) return;
            double end = origin + extent;
            if (end <= start)
            {
                if (before is null || end > before.Value.B) { previous = before; before = (origin, end); }
                else if (previous is null || end > previous.Value.B) previous = (origin, end);
            }
            if (origin >= start + length)
            {
                if (after is null || origin < after.Value.A) { next = after; after = (origin, end); }
                else if (next is null || origin < next.Value.A) next = (origin, end);
            }
        }

        public EqualGaps? Spacing(double cross)
        {
            EqualGaps? result = null;
            if (before is { } l && after is { } r && Pixels.IsWhole(l.B + (r.A - l.B - length) / 2))
            {
                double gap = (r.A - l.B - length) / 2;
                result = MatchGap(l.B + gap, new(l.B, r.A - gap, gap, cross));
            }
            if (before is { } b && previous is { } p)
            {
                double gap = b.A - p.B;
                result = MatchGap(b.B + gap, new(p.B, b.B, gap, cross)) ?? result;
            }
            if (after is { } a && next is { } n)
            {
                double gap = n.A - a.B;
                result = MatchGap(a.A - gap - length, new(a.A - gap, a.B, gap, cross)) ?? result;
            }
            return result;
        }

        private bool spacing;

        private EqualGaps? MatchGap(double position, EqualGaps gaps)
        {
            if (gaps.Length <= 0 || gaps.Length * scale < 4) return null;
            if (Pixels.Same(position, start + Delta) && (Line.HasValue || spacing)) return gaps;
            Check(position, start);
            if (!Pixels.Same(position, start + Delta)) return null;
            Line = null;
            spacing = true;
            return gaps;
        }

        public void Consider(double origin, double extent)
        {
            if (!enabled || (Line.HasValue && Delta == 0)) return;
            Match(origin);
            Match(origin + extent);
            Match(origin + extent / 2, side: false);
        }

        private void Match(double target, bool side = true)
        {
            if (move || leading) Check(target, start, side);
            if (move || !leading) Check(target, start + length, side);
            if (move) Check(target, start + length / 2, side: false);
        }

        private void Check(double target, double anchor, bool side = true)
        {
            double delta = target - anchor;
            if ((!side && !Pixels.IsWhole((move ? start : anchor) + delta)) || Math.Abs(delta) * scale > Radius ||
                ((Line.HasValue || spacing) && Math.Abs(delta) >= Math.Abs(Delta))) return;
            if (!move && length + (leading ? -delta : delta) < 1) return;
            Line = target;
            Delta = delta;
        }
    }
}

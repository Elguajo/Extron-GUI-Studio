namespace Editor.Core.Model;

// A layer's place in pixels of the canvas, to the hundredth whatever the zoom. A maker's format that takes whole
// pixels alone rounds them itself.
public readonly record struct PixelRect(double X, double Y, double Width, double Height)
{
    public double X { get; init => field = Pixels.Round(value); } = Pixels.Round(X);
    public double Y { get; init => field = Pixels.Round(value); } = Pixels.Round(Y);
    public double Width { get; init => field = Pixels.Round(value); } = Pixels.Round(Width);
    public double Height { get; init => field = Pixels.Round(value); } = Pixels.Round(Height);
    public double Right => Pixels.Round(X + Width);
    public double Bottom => Pixels.Round(Y + Height);
}

// Which part of the selection frame is held: four corners and four sides, as in Figma.
[Flags]
public enum Grip { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

// The six alignments of Figma's Design panel: three edges or centres on each axis (05-010).
public enum LayerAlign { Left, HorizontalCenter, Right, Top, VerticalCenter, Bottom }

// Which way a row of layers runs: gaps are between left and right sides, or between tops and bottoms (05-010).
public enum LayerAxis { Horizontal, Vertical }

// What scattered layers are put into (05-058)
public enum TidyShape { Row, Column, Grid }

// The canvas's move and resize as pure arithmetic over the rect the gesture started from, so a drag at any zoom
// lands on the same pixels as the same movement made in panel pixels. dx and dy are in panel pixels, not rounded. The
// mouse puts what it moves on whole pixels; a side it does not move keeps its fraction.
public static class LayerGeometry
{
    // The smallest frame around several layers; null for none
    public static PixelRect? Bounds(IEnumerable<PixelRect> rects)
    {
        PixelRect? bounds = null;
        foreach (var rect in rects)
        {
            if (bounds is not { } b) { bounds = rect; continue; }
            double x = Math.Min(b.X, rect.X), y = Math.Min(b.Y, rect.Y);
            bounds = new PixelRect(x, y, Math.Max(b.Right, rect.Right) - x, Math.Max(b.Bottom, rect.Bottom) - y);
        }
        return bounds;
    }

    // The rule alone: the status bar asks it of every layer after every edit, the agent's check of every layer it reads
    internal static bool Outside(PixelRect rect, CanvasSize size) =>
        rect.X < 0 || rect.Y < 0 || rect.Right > size.Width || rect.Bottom > size.Height;

    private static double Round(double value) => Pixels.ToWhole(value);

    // A layer put against one side or the centre line of a frame; its size and the other axis stay. The centre is
    // exact, also between two pixels.
    public static PixelRect Align(PixelRect rect, PixelRect frame, LayerAlign align) => align switch
    {
        LayerAlign.Left => rect with { X = frame.X },
        LayerAlign.HorizontalCenter => rect with { X = frame.X + (frame.Width - rect.Width) / 2 },
        LayerAlign.Right => rect with { X = frame.Right - rect.Width },
        LayerAlign.Top => rect with { Y = frame.Y },
        LayerAlign.VerticalCenter => rect with { Y = frame.Y + (frame.Height - rect.Height) / 2 },
        LayerAlign.Bottom => rect with { Y = frame.Bottom - rect.Height },
        _ => throw new ArgumentOutOfRangeException(nameof(align))
    };

    // Layers in a row with equal gaps, in the order they stand now; sizes and the other axis stay. Without a gap the
    // common frame stays and the free space is shared equally, in parts of a pixel where it does not divide;
    // layers wider than the frame overlap equally (Figma). With a gap the first layer stays and the rest follow it.
    public static IReadOnlyList<PixelRect> Space(IReadOnlyList<PixelRect> rects, LayerAxis axis, double? gap = null)
    {
        var spaced = rects.ToArray();
        if (rects.Count < 2) return spaced;
        var row = Row(rects, axis);
        double start = From(rects[row[0]], axis), sizes = 0, taken = 0;
        foreach (var rect in rects) sizes += Length(rect, axis);
        double free = rects.Max(rect => From(rect, axis) + Length(rect, axis)) - start - sizes;
        for (int i = 0; i < row.Count; i++)
        {
            var rect = rects[row[i]];
            double at = start + taken + (gap is { } fixedGap ? fixedGap * i : free * i / (row.Count - 1));
            spaced[row[i]] = axis == LayerAxis.Horizontal ? rect with { X = at } : rect with { Y = at };
            taken += Length(rect, axis);
        }
        return spaced;
    }

    // The gap a row of layers already has; null when the gaps differ or layers overlap on this axis.
    public static double? Gap(IReadOnlyList<PixelRect> rects, LayerAxis axis) => Gaps(rects, axis).Same;

    // The same with whether there is a gap at all: StepGaps closes only those. Both from one sorting of the row.
    public static (double? Same, bool Any) Gaps(IReadOnlyList<PixelRect> rects, LayerAxis axis)
    {
        if (rects.Count < 2) return (null, false);
        var row = Row(rects, axis);
        double first = Between(rects, row, 1, axis);
        bool same = first >= 0, any = first > 0;
        for (int i = 2; i < row.Count && (same || !any); i++)
        {
            double gap = Between(rects, row, i, axis);
            same &= Pixels.Same(gap, first);
            any |= gap > 0;
        }
        return (same ? first : null, any);
    }

    // Every gap of the row grows or shrinks by the same number of pixels, the first layer stays (05-057). Unlike Space
    // the gaps may differ and still do after it. Shrinking stops at 0: layers that touch or overlap come no closer.
    public static IReadOnlyList<PixelRect> StepGaps(IReadOnlyList<PixelRect> rects, LayerAxis axis, double by)
    {
        var stepped = rects.ToArray();
        var row = Row(rects, axis);
        double shift = 0;
        for (int i = 1; i < row.Count; i++)
        {
            double gap = Between(rects, row, i, axis);
            shift += by >= 0 ? by : Math.Max(by, Math.Min(0, -gap));
            var rect = rects[row[i]];
            stepped[row[i]] = axis == LayerAxis.Horizontal ? rect with { X = rect.X + shift } : rect with { Y = rect.Y + shift };
        }
        return stepped;
    }

    private static double Between(IReadOnlyList<PixelRect> rects, List<int> row, int i, LayerAxis axis) =>
        Between(From(rects[row[i - 1]], axis) + Length(rects[row[i - 1]], axis), From(rects[row[i]], axis));

    // Layers that touch have no gap, also where their thirds of a pixel were rounded apart
    internal static double Between(double end, double next) => Pixels.Same(end, next) ? 0 : Pixels.Round(next - end);

    // Scattered layers put into a row, a column or a grid (05-058), as Figma's Tidy up but with the shape named instead of
    // guessed. They are read as a text, line by line; sizes and the group's top left corner stay. The gaps are the ones
    // the group has on that axis, on average; without any, those of the other axis; without those 16. What would leave the
    // room gets smaller gaps and moves back into it; null: it does not fit even without gaps.
    public static IReadOnlyList<PixelRect>? Tidy(IReadOnlyList<PixelRect> rects, TidyShape shape, int width, int height)
    {
        if (rects.Count < 2) return null;
        var lines = Lines(rects);
        int most = lines.Max(line => line.Count);
        int columns = shape switch
        {
            TidyShape.Row => rects.Count,
            TidyShape.Column => 1,
            _ => lines.Count > 1 && most > 1 ? most : (int)Math.Ceiling(Math.Sqrt(rects.Count))
        };
        int[] order = [.. lines.SelectMany(line => line)];
        double[] wide = [.. Enumerable.Range(0, columns).Select(c => order.Where((_, i) => i % columns == c).Max(i => rects[i].Width))];
        double[] tall = [.. order.Chunk(columns).Select(line => line.Max(i => rects[i].Height))];
        double? across = GapAcross(rects, lines), down = GapDown(rects, lines);
        double gapX = across ?? down ?? 16, gapY = down ?? across ?? 16;
        if (wide.Length > 1) gapX = Math.Min(gapX, Math.Floor((width - wide.Sum()) / (wide.Length - 1)));
        if (tall.Length > 1) gapY = Math.Min(gapY, Math.Floor((height - tall.Sum()) / (tall.Length - 1)));
        if (wide.Sum() > width || tall.Sum() > height) return null;
        double left = Math.Clamp(rects.Min(rect => rect.X), 0, width - wide.Sum() - gapX * (wide.Length - 1));
        double top = Math.Clamp(rects.Min(rect => rect.Y), 0, height - tall.Sum() - gapY * (tall.Length - 1));
        var tidy = rects.ToArray();
        for (int i = 0; i < order.Length; i++)
        {
            int column = i % columns, line = i / columns;
            tidy[order[i]] = rects[order[i]] with { X = left + wide.Take(column).Sum() + gapX * column, Y = top + tall.Take(line).Sum() + gapY * line };
        }
        return tidy;
    }

    // Layers that stand beside each other are one line: they share at least half of the lower one's height
    internal static List<List<int>> Lines(IReadOnlyList<PixelRect> rects)
    {
        var lines = new List<List<int>>();
        foreach (int i in Row(rects, LayerAxis.Vertical))
        {
            var rect = rects[i];
            var beside = lines.Find(line => rects[line[0]] is var first &&
                2 * (Math.Min(first.Bottom, rect.Bottom) - Math.Max(first.Y, rect.Y)) >= Math.Min(first.Height, rect.Height));
            if (beside is null) lines.Add([i]);
            else beside.Add(i);
        }
        return [.. lines.Select(line => line.OrderBy(i => rects[i].X).ToList())];
    }

    // Between the columns where the layers already stand in some, else between neighbours of a line: a tidy grid of
    // different widths keeps its gap
    private static double? GapAcross(IReadOnlyList<PixelRect> rects, List<List<int>> lines)
    {
        int columns = lines.Max(line => line.Count);
        var between = Enumerable.Range(1, columns - 1).Select(c =>
            lines.Where(line => line.Count > c).Min(line => rects[line[c]].X) - lines.Where(line => line.Count >= c).Max(line => rects[line[c - 1]].Right));
        return Average(between) ?? Average(lines.SelectMany(line => line.Skip(1).Zip(line, (next, one) => rects[next].X - rects[one].Right)));
    }

    private static double? GapDown(IReadOnlyList<PixelRect> rects, List<List<int>> lines) =>
        Average(lines.Skip(1).Zip(lines, (next, line) => next.Min(i => rects[i].Y) - line.Max(i => rects[i].Bottom)));

    private static double? Average(IEnumerable<double> gaps) => gaps.Where(gap => gap >= 0).ToList() is { Count: > 0 } real ? Round(real.Average()) : null;

    // Layers that start at the same pixel keep the order they were given in
    private static List<int> Row(IReadOnlyList<PixelRect> rects, LayerAxis axis) =>
        [.. Enumerable.Range(0, rects.Count).OrderBy(i => From(rects[i], axis))];

    private static double From(PixelRect rect, LayerAxis axis) => axis == LayerAxis.Horizontal ? rect.X : rect.Y;
    private static double Length(PixelRect rect, LayerAxis axis) => axis == LayerAxis.Horizontal ? rect.Width : rect.Height;

    // Shift keeps the move on one axis, the one the pointer went further along (Figma).
    public static PixelRect Move(PixelRect start, double dx, double dy, bool oneAxis = false)
    {
        if (oneAxis)
        {
            if (Math.Abs(dx) >= Math.Abs(dy)) dy = 0;
            else dx = 0;
        }
        return start with { X = Moved(start.X, dx), Y = Moved(start.Y, dy) };

        static double Moved(double at, double by) => by == 0 ? at : Round(at + by);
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
            double ratio = start.Width / start.Height;
            if (horizontal && vertical)
            {
                // A corner: the side that grew more (relative to its start) leads
                if (Math.Abs(width / start.Width - 1) >= Math.Abs(height / start.Height - 1)) height = width / ratio;
                else width = height * ratio;
            }
            else if (horizontal) height = width / ratio;
            else if (vertical) width = height * ratio;
        }

        double w = width == start.Width ? width : Math.Max(1, Round(width)), h = height == start.Height ? height : Math.Max(1, Round(height));
        double cx = start.X + start.Width / 2.0, cy = start.Y + start.Height / 2.0;
        double x, y;
        // A side that is held, or resized through the ratio while the other axis is held, grows from where it
        // makes sense: from the centre with Alt, from the opposite side otherwise, about the middle when only
        // the other axis is held (Shift on a side handle).
        if (w == start.Width) x = start.X;
        else if (fromCenter || (keepRatio && !horizontal)) x = Round(cx - w / 2.0);
        else x = left ? start.Right - w : start.X;
        if (h == start.Height) y = start.Y;
        else if (fromCenter || (keepRatio && !vertical)) y = Round(cy - h / 2.0);
        else y = top ? start.Bottom - h : start.Y;
        return new PixelRect(x, y, w, h);
    }

    // Layers turned a quarter to the right about the middle of their common frame, or mirrored in it (05-126). The frame moves
    // by whole pixels, half a one is dropped towards zero: what stood on whole pixels stays on them, and four turns lead back.
    public static IReadOnlyList<PixelRect> Turn(IReadOnlyList<PixelRect> rects, LayerTurn turn)
    {
        if (Bounds(rects) is not { } frame) return rects;
        return [.. rects.Select(rect => Turn(rect, frame, turn))];
    }

    internal static PixelRect Turn(PixelRect rect, PixelRect frame, LayerTurn turn)
    {
        double aside = Math.Truncate((frame.Width - frame.Height) / 2);
        return turn switch
        {
            LayerTurn.Right => new PixelRect(frame.X + aside + frame.Bottom - rect.Bottom, frame.Y - aside + rect.X - frame.X, rect.Height, rect.Width),
            LayerTurn.FlipHorizontal => rect with { X = frame.X + frame.Right - rect.Right },
            LayerTurn.FlipVertical => rect with { Y = frame.Y + frame.Bottom - rect.Bottom },
            _ => throw new ArgumentOutOfRangeException(nameof(turn))
        };
    }

    // Several layers stretched with their common frame (05-061), places and sizes alike. In whole pixels equal sizes stay
    // equal, layers that touch keep touching and the outer ones stay on the frame; a gap may differ by a pixel. No layer
    // gets smaller than 1 px.
    public static IReadOnlyList<PixelRect> Scale(IReadOnlyList<PixelRect> rects, PixelRect to)
    {
        if (Bounds(rects) is not { } from || from == to) return rects;
        if (rects.Count == 1) return [to];
        var across = Stretch([.. rects.Select(rect => (rect.X, rect.Width))], from.X, from.Width, to.X, to.Width);
        var down = Stretch([.. rects.Select(rect => (rect.Y, rect.Height))], from.Y, from.Height, to.Y, to.Height);
        return [.. across.Zip(down, (x, y) => new PixelRect(x.At, y.At, x.Length, y.Length))];
    }

    private static List<(double At, double Length)> Stretch(List<(double At, double Length)> spans, double from, double length, double to, double newLength)
    {
        // This way they only move
        if (newLength == length) return spans.ConvertAll(span => (span.At + to - from, span.Length));
        double scale = newLength / Math.Max(1, length);
        var starts = spans.Select(span => span.At).ToHashSet();
        var ends = spans.Select(span => Pixels.Round(span.At + span.Length)).ToHashSet();
        double Place(double at) => at == Pixels.Round(from + length) ? to + newLength : to + Round((at - from) * scale);
        return spans.ConvertAll(span =>
        {
            double end = Pixels.Round(span.At + span.Length);
            // Beside a neighbour both sides are rounded as places, or a line of the background would open between the two
            bool touches = starts.Contains(end) || ends.Contains(span.At);
            double size = Math.Max(1, touches ? Place(end) - Place(span.At) : Round(span.Length * scale));
            return (Math.Min(Place(span.At), to + newLength - size), size);
        });
    }
}

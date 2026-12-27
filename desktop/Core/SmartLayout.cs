namespace Extron.Studio.Core;

// Rects that already stand evenly: a row, a column or a grid (05-106), what Figma calls a Smart selection. A slot is a
// place in reading order, line by line. The gaps belong to the places, so whatever is put into the slots keeps them.
public sealed class SmartLayout
{
    // "Equal gaps" spreads a remainder by whole pixels, so its row counts as even too
    private const int Slack = 1;

    private readonly IReadOnlyList<PixelRect> rects;
    private readonly int[] across, down;
    private readonly double alignX, alignY;  // where a rect stands in a wider cell of a grid: 0 start, .5 middle, 1 end

    // The rect in every slot, by its index among those given
    public IReadOnlyList<int> Order { get; }
    // How many stand in a line: all of them in a row, one in a column
    public int Columns { get; }
    // Null for a grid
    public LayerAxis? Axis { get; }

    private SmartLayout(IReadOnlyList<PixelRect> rects, IReadOnlyList<int> order, int columns, LayerAxis? axis, int[] across, int[] down, double alignX = 0, double alignY = 0) =>
        (this.rects, Order, Columns, Axis, this.across, this.down, this.alignX, this.alignY) = (rects, order, columns, axis, across, down, alignX, alignY);

    // Null when the gaps differ, the rects overlap, or stand like stairs with no line through them all
    public static SmartLayout? Of(IReadOnlyList<PixelRect> rects) => rects.Count < 2 ? null
        : Line(rects, LayerAxis.Horizontal) ?? Line(rects, LayerAxis.Vertical) ?? Grid(rects);

    private static SmartLayout? Line(IReadOnlyList<PixelRect> rects, LayerAxis axis)
    {
        bool row = axis == LayerAxis.Horizontal;
        if (rects.Max(r => row ? r.Y : r.X) >= rects.Min(r => row ? r.Bottom : r.Right)) return null;
        int[] order = [.. Enumerable.Range(0, rects.Count).OrderBy(i => row ? rects[i].X : rects[i].Y)];
        int[] gaps = [.. order.Skip(1).Zip(order, (next, one) => row ? rects[next].X - rects[one].Right : rects[next].Y - rects[one].Bottom)];
        if (!Even(gaps)) return null;
        return new(rects, order, row ? rects.Count : 1, axis, row ? gaps : [], row ? [] : gaps);
    }

    // Whole lines, only the last may be shorter. Its columns stand in line, or no gap between them could be told.
    private static SmartLayout? Grid(IReadOnlyList<PixelRect> rects)
    {
        var lines = LayerGeometry.Lines(rects);
        int columns = lines[0].Count;
        if (lines.Count < 2 || columns < 2 || lines.SkipLast(1).Any(line => line.Count != columns) || lines[^1].Count > columns) return null;
        int[] order = [.. lines.SelectMany(line => line)];
        var x = Cells(columns, c => order.Where((_, slot) => slot % columns == c).Select(i => (rects[i].X, rects[i].Width)));
        var y = Cells(lines.Count, l => lines[l].Select(i => (rects[i].Y, rects[i].Height)));
        int[] across = Between(x), down = Between(y);
        if (!Even(across) || !Even(down)) return null;
        double? alignX = Alignment(order.Select((i, slot) => (rects[i].X, rects[i].Width, x[slot % columns])));
        double? alignY = Alignment(order.Select((i, slot) => (rects[i].Y, rects[i].Height, y[slot / columns])));
        return alignX is { } ax && alignY is { } ay ? new(rects, order, columns, null, across, down, ax, ay) : null;
    }

    private static bool Even(int[] gaps) => gaps.Length == 0 || (gaps.Min() >= 0 && gaps.Max() - gaps.Min() <= Slack);

    private static (int From, int Length)[] Cells(int count, Func<int, IEnumerable<(int From, int Length)>> spans) =>
        [.. Enumerable.Range(0, count).Select(spans).Select(cell => cell.ToList()).Select(cell =>
        {
            int from = cell.Min(span => span.From);
            return (from, cell.Max(span => span.From + span.Length) - from);
        })];

    private static int[] Between((int From, int Length)[] cells) => [.. cells.Skip(1).Zip(cells, (next, one) => next.From - one.From - one.Length)];

    private static double? Alignment(IEnumerable<(int From, int Length, (int From, int Length) Cell)> placed)
    {
        var all = placed.ToList();
        foreach (double align in new[] { 0, .5, 1 })
            if (all.All(one => Math.Abs(Inside(one.Cell.From, one.Cell.Length, one.Length, align) - one.From) <= (align == .5 ? Slack : 0))) return align;
        return null;
    }

    private static int Inside(int from, int room, int length, double align) => (int)Math.Round(from + (room - length) * align, MidpointRounding.AwayFromZero);

    // The gap behind a slot: to the next one of its line, or to the line below. Null at the end.
    public int? GapAfter(int slot, LayerAxis axis)
    {
        if (Next(slot, axis) is null) return null;
        return axis == LayerAxis.Horizontal ? across[slot % Columns] : down[slot / Columns];
    }

    // The one gap everywhere on the axis; null when a remainder makes them differ, or there is none
    public int? Gap(LayerAxis axis) => (axis == LayerAxis.Horizontal ? across : down).Distinct().ToList() is [var same] ? same : null;

    public int? Next(int slot, LayerAxis axis)
    {
        int next = axis == LayerAxis.Horizontal ? slot + 1 : slot + Columns;
        return next < Order.Count && (axis == LayerAxis.Vertical || next % Columns != 0) ? next : null;
    }

    // The rects of another order, slot by slot. It may leave some out, the rest close up, or name one twice: that takes
    // a place more. The first place stays. gap: a new one everywhere on that axis.
    public IReadOnlyList<PixelRect> Lay(IReadOnlyList<int> order, (LayerAxis Axis, int Gap)? gap = null)
    {
        if (order.Count == 0) return [];
        int columns = Axis == LayerAxis.Horizontal ? order.Count : Columns;
        int left = rects.Min(rect => rect.X), top = rects.Min(rect => rect.Y);
        int[] wide = [.. Enumerable.Range(0, Math.Min(columns, order.Count)).Select(c => order.Where((_, slot) => slot % columns == c).Max(i => rects[i].Width))];
        int[] tall = [.. order.Chunk(columns).Select(line => line.Max(i => rects[i].Height))];
        int[] x = Starts(left, wide, across, LayerAxis.Horizontal), y = Starts(top, tall, down, LayerAxis.Vertical);
        return [.. order.Select((i, slot) =>
        {
            int c = slot % columns, l = slot / columns;
            var rect = rects[i];
            // In a row and a column each keeps its own place on the other axis
            return rect with
            {
                X = Axis == LayerAxis.Vertical ? rect.X : Inside(x[c], wide[c], rect.Width, alignX),
                Y = Axis == LayerAxis.Horizontal ? rect.Y : Inside(y[l], tall[l], rect.Height, alignY)
            };
        })];

        int[] Starts(int from, int[] lengths, int[] gaps, LayerAxis axis)
        {
            var starts = new int[lengths.Length];
            for (int i = 0, at = from; i < lengths.Length; i++)
            {
                starts[i] = at;
                at += lengths[i] + (gap is { } wanted && wanted.Axis == axis ? wanted.Gap : gaps.Length == 0 ? 0 : gaps[Math.Min(i, gaps.Length - 1)]);
            }
            return starts;
        }
    }

    // The same places for rects of other sizes. Where the held one keeps its left side, the whole row begins where it did;
    // where it keeps the right one, the row ends there. Otherwise the held one stands exactly where it is given.
    public IReadOnlyList<PixelRect> Resized(IReadOnlyList<PixelRect> sized, int held)
    {
        var laid = new SmartLayout(sized, Order, Columns, Axis, across, down, alignX, alignY).Lay(Order);
        var (from, to, at) = (rects[held], sized[held], laid[Order.Index().First(slot => slot.Item == held).Index]);
        // In a row and a column each has its own place on the other axis already
        int dx = Axis == LayerAxis.Vertical ? 0 : Shift(from.X, from.Right, to.X, to.Right, at.X, alignX, rects.Max(r => r.Right), laid.Max(r => r.Right));
        int dy = Axis == LayerAxis.Horizontal ? 0 : Shift(from.Y, from.Bottom, to.Y, to.Bottom, at.Y, alignY, rects.Max(r => r.Bottom), laid.Max(r => r.Bottom));
        return [.. laid.Select(rect => rect with { X = rect.X + dx, Y = rect.Y + dy })];

        int Shift(int start, int end, int newStart, int newEnd, int laidStart, double align, int rowEnd, int laidEnd) =>
            newStart == start && (Axis is not null || align == 0) ? 0 : newEnd == end && Axis is not null ? rowEnd - laidEnd : newStart - laidStart;
    }

    // The order with some taken out and put together before a slot; Order.Count puts them at the end
    public IReadOnlyList<int> Moved(IReadOnlyCollection<int> moved, int slot)
    {
        var held = Order.Where(moved.Contains).ToList();
        var order = Order.Where(i => !moved.Contains(i)).ToList();
        order.InsertRange(slot - Order.Take(slot).Count(moved.Contains), held);
        return order;
    }

    public IReadOnlyList<int> Swapped(int one, int other) => [.. Order.Select(i => i == one ? other : i == other ? one : i)];
}

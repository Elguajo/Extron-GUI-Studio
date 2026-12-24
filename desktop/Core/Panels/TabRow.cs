namespace Extron.Studio.Core.Panels;

// The project tabs of the top bar (05-054): how wide they are and which one is shown after another is closed. The rules
// are Figma's: all tabs are the same width and share the room once it is short.
public static class TabRow
{
    public const double Full = 200, LeastShown = 120, Roomy = 72;

    // The width of a tab and of the one shown, which keeps its name and its cross while the others shrink
    public static (double Each, double Shown) Widths(int count, double room)
    {
        if (count <= 0) return (Full, Full);
        room = Math.Max(0, room);
        double each = Math.Min(Full, Math.Floor(room / count));
        if (count == 1 || each >= LeastShown) return (each, each);
        double shown = Math.Min(LeastShown, Math.Floor(room));
        return (Math.Floor((room - shown) / (count - 1)), shown);
    }

    // The tab shown once the one at this place is closed: the next, after the last the one before it. −1: none is left.
    public static int After(int closed, int left) => Math.Min(closed, left - 1);

    // The place of a dragged tab with the mouse at x: it changes with a neighbour past the neighbour's middle
    public static int Place(IReadOnlyList<double> widths, int at, double x)
    {
        double left = widths.Take(at).Sum(), right = left + widths[at];
        while (at > 0 && x < left - widths[at - 1] / 2) left -= widths[--at];
        while (at < widths.Count - 1 && x > right + widths[at + 1] / 2) right += widths[++at];
        return at;
    }
}

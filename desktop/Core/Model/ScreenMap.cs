namespace Editor.Core.Model;

public enum ScreenKind { Page, Popup, Offline }

public readonly record struct ScreenPlace(int X, int Y);

// Where the screens stand on the canvas (05-084), in panel pixels, Design and Logic alike. A project whose screens were
// never moved has them in a row, as before.
public static class ScreenMap
{
    public const int Gap = 240;  // between screens; the names need room
    public const int Below = 400;  // between two lines: a name keeps its size while the map is seen small (05-102)
    private const int Close = 80;  // screens let go nearer than this would run into each other
    public const int Farthest = 1_000_000;

    // own: the place each screen was given, or null. One added later stands to the right of the others.
    public static IReadOnlyList<ScreenPlace> Places(IReadOnlyList<ScreenPlace?> own, PanelSize size)
    {
        int next = own.Any(place => place is not null) ? own.Max(place => place?.X ?? int.MinValue) + size.Width + Gap : 0;
        var places = new ScreenPlace[own.Count];
        for (int i = 0; i < own.Count; i++)
        {
            places[i] = own[i] ?? new(next, 0);
            if (own[i] is null) next += size.Width + Gap;
        }
        return places;
    }

    // The place asked for, or the nearest beside, above or below another screen when it would run into one
    public static ScreenPlace Free(IReadOnlyCollection<ScreenPlace> others, ScreenPlace wanted, PanelSize size)
    {
        bool Clear(ScreenPlace at) => Math.Abs(at.X) <= Farthest && Math.Abs(at.Y) <= Farthest &&
            others.All(other => Math.Abs(at.X - other.X) >= size.Width + Close || Math.Abs(at.Y - other.Y) >= size.Height + Close);
        if (Clear(wanted)) return wanted;
        int across = size.Width + Gap, down = size.Height + Below;
        return others.SelectMany(other => new ScreenPlace[]
            {
                new(other.X - across, wanted.Y), new(other.X + across, wanted.Y), new(wanted.X, other.Y - down), new(wanted.X, other.Y + down),
                new(other.X - across, other.Y), new(other.X + across, other.Y), new(other.X, other.Y - down), new(other.X, other.Y + down)
            })
            .Where(Clear).OrderBy(at => Math.Pow((double)at.X - wanted.X, 2) + Math.Pow((double)at.Y - wanted.Y, 2)).Cast<ScreenPlace?>().FirstOrDefault() ?? wanted;
    }

    // By the links: the start page on the left, then the pages it leads to, then theirs; a popup under the page that opens
    // it. A column stands level with the middle of the others. What nothing leads to lies in a row below.
    // buttons: a screen's, from the top left, so the arrows cross less.
    public static IReadOnlyDictionary<string, ScreenPlace> ByLinks(IReadOnlyList<FlowScreen> screens, IReadOnlyList<VisualLink> links, string start, PanelSize size)
    {
        var flow = new ScreenFlow(screens, links, start);
        var columns = new List<List<string>>();
        foreach (var (key, depth) in flow.Depths)
        {
            while (columns.Count <= depth) columns.Add([]);
            columns[depth].Add(key);
        }
        int across = size.Width + Gap, down = size.Height + Below, tallest = columns.Select(column => column.Count).DefaultIfEmpty().Max();
        var places = new Dictionary<string, ScreenPlace>(StringComparer.Ordinal);
        for (int x = 0; x < columns.Count; x++)
            for (int y = 0; y < columns[x].Count; y++) places[columns[x][y]] = new(x * across, y * down + (tallest - columns[x].Count) * down / 2);
        int rest = 0;
        foreach (var screen in screens.Where(screen => !places.ContainsKey(screen.Key))) places[screen.Key] = new(rest++ * across, tallest * down);
        return places;
    }
}

// A screen as the links see it: its buttons in reading order
public sealed record FlowScreen(string Key, ScreenKind Kind, IReadOnlyList<string> Buttons);

public enum FlowProblem { NoWayIn, NoWayOut }

// The way through the screens that the links make (05-084)
public sealed class ScreenFlow
{
    private readonly List<(string Key, int Depth)> depths = [];

    // The screens the start page leads to, each with how many page changes away it is. A popup follows the page that
    // opens it and counts with it.
    public IReadOnlyList<(string Key, int Depth)> Depths => depths;

    // The screens nothing leads to and those there is no way on from. A project without links is run by its program, so
    // nothing is said of it. The start page is not told of: with no way on from it the others have no way in.
    public IReadOnlyList<(string Key, FlowProblem Problem)> Problems { get; }

    public ScreenFlow(IReadOnlyList<FlowScreen> screens, IReadOnlyList<VisualLink> links, string start)
    {
        var kinds = screens.ToDictionary(screen => screen.Key, screen => screen.Kind, StringComparer.Ordinal);
        var from = links.ToLookup(link => link.Source, StringComparer.Ordinal);
        var ways = screens.ToDictionary(screen => screen.Key, screen => screen.Buttons.SelectMany(button => from[button]).ToList(), StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var stuck = new HashSet<string>(StringComparer.Ordinal);
        List<string> pages = ways.ContainsKey(start) ? [start] : [];
        seen.UnionWith(pages);
        for (int depth = 0; pages.Count > 0; depth++)
        {
            var next = new List<string>();
            foreach (string page in pages)
            {
                bool leaves = false;
                depths.Add((page, depth));
                // The page with every popup opened from it: they are one place to be in
                var here = new List<string> { page };
                for (int i = 0; i < here.Count; i++)
                    foreach (var link in ways[here[i]])
                    {
                        if (!kinds.TryGetValue(link.Target, out var kind)) continue;
                        if (link.Action == StudioAction.Navigate && kind == ScreenKind.Page)
                        {
                            leaves |= link.Target != page;
                            if (seen.Add(link.Target)) next.Add(link.Target);
                        }
                        else if (link.Action == StudioAction.ShowPopup && kind == ScreenKind.Popup && !here.Contains(link.Target))
                        {
                            here.Add(link.Target);
                            if (seen.Add(link.Target)) depths.Add((link.Target, depth));
                        }
                    }
                if (!leaves && page != start) stuck.Add(page);
            }
            pages = next;
        }
        foreach (var popup in screens.Where(screen => screen.Kind == ScreenKind.Popup))
            if (!links.Any(link => link.Action == StudioAction.HidePopup && link.Target == popup.Key) && !ways[popup.Key].Any(link => link.Target != popup.Key && link.Action != StudioAction.HidePopup)) stuck.Add(popup.Key);
        Problems = links.Count == 0 ? [] : [.. screens.Where(screen => screen.Kind != ScreenKind.Offline && (!seen.Contains(screen.Key) || stuck.Contains(screen.Key)))
            .Select(screen => (screen.Key, seen.Contains(screen.Key) ? FlowProblem.NoWayOut : FlowProblem.NoWayIn))];
    }
}

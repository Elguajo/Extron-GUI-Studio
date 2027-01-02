using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Core.Panels;

// A piece of a found name or note: the part that was looked for stands out
public sealed record FoundPart(string Text, bool Match);

// A line of the results: the head of a group (Head) or a screen or a layer in it. Layer null: the screen itself.
// Kind is the row's kind in the lists: a screen's as in ScreenList, a layer's own.
public sealed record FoundRow(string Group, string? Screen, string? Layer, string Kind, IReadOnlyList<FoundPart> Name, IReadOnlyList<FoundPart> Note, int Count = 0, bool Open = true)
{
    public bool Head => Screen is null;
    public string Text => string.Concat(Name.Select(part => part.Text));
    internal bool Same(FoundRow other) => (Group, Screen, Layer) == (other.Group, other.Screen, other.Layer);
}

// The search that takes the place of the two lists (05-122), as Figma's Find: screens of the whole project, then layers of
// the screen shown or of every screen. A layer is found by its name, by the words on it and by its number. The session
// stays the only source, so the results follow every edit, undo and change of the screen.
public sealed class LayerSearch(EditorSession session)
{
    public const string ScreensGroup = "";  // the group of screens; the others are named by the key of their screen

    private readonly HashSet<string> folded = [];
    private IReadOnlyList<FoundRow> rows = [];
    private IReadOnlyList<(string Kind, int Count)> kinds = [];
    private (Document?, string, string, bool, string?, bool, bool)? asked;
    private FoundRow? current;
    private string text = "";
    private bool shown;  // the current result has been gone to: the next step leaves it

    // Another text starts from its first result
    public string Text { get => text; set { if (text == value) return; text = value; current = null; shown = false; } }
    public bool AllScreens { get; set; }
    public string? Kind { get; set; }  // only layers of this kind; null: every kind and the screens
    public bool MatchCase { get; set; }
    public bool WholeWords { get; set; }
    public bool Narrowed => Kind is not null || MatchCase || WholeWords;

    // Every result, those in a folded group too
    public int Total { get { Read(); return field; } private set; }

    // The kinds in the results with their numbers, whatever Kind is chosen
    public IReadOnlyList<(string Kind, int Count)> Kinds { get { Read(); return kinds; } }

    // The same list comes back until something in it changes
    public IReadOnlyList<FoundRow> Rows() { Read(); return rows; }

    public FoundRow? Current { get { Read(); return current; } }

    public void Fold(string group)
    {
        if (!folded.Remove(group)) folded.Add(group);
        asked = null;
    }

    // The next result or the one before, round the ends. The first step of a new search goes to the first result itself.
    public bool Step(int by)
    {
        var found = Rows().Where(row => !row.Head).ToList();
        if (found.Count == 0) return false;
        int at = current is null ? -1 : found.FindIndex(row => row.Same(current));
        Show(found[at < 0 ? 0 : !shown && by > 0 ? at : (at + by + found.Count) % found.Count]);
        return true;
    }

    // Selects what the row stands for
    public void Show(FoundRow row)
    {
        if (row.Screen is not { } screen) return;
        (current, shown) = (row, true);
        if (row.Layer is { } layer) { session.Select(layer); return; }
        session.Select(null);
        session.ShowScreen(screen);
    }

    private void Read()
    {
        string look = Text.Trim();
        var now = (session.Blank ? null : session.Document, session.Blank ? "" : session.ActiveScreen, look, AllScreens, Kind, MatchCase, WholeWords);
        if (asked is { } before && ReferenceEquals(before.Item1, now.Item1) && before == now) return;
        asked = now;
        var list = new List<FoundRow>();
        var counts = new Dictionary<string, int>();
        int total = 0;
        void Add(string group, IReadOnlyList<FoundPart> name, List<FoundRow> found)
        {
            if (found.Count == 0) return;
            bool open = !folded.Contains(group);
            list.Add(new(group, null, null, "", name, [], found.Count, open));
            if (open) list.AddRange(found);
            total += found.Count;
        }

        if (!session.Blank && look.Length > 0)
        {
            if (Kind is null)
                Add(ScreensGroup, [], session.Screens.Where(screen => At(screen.Name, look) >= 0)
                    .Select(screen => new FoundRow(ScreensGroup, screen.Key, null, KindOf(screen), Parts(screen.Name, look), [])).ToList());
            foreach (var screen in session.Screens.Where(screen => AllScreens || screen.Key == session.ActiveScreen))
            {
                var found = new List<FoundRow>();
                foreach (var layer in screen.Layers.Reverse())  // the front one on top, as in the list
                {
                    if (Find(layer, look) is not { } note) continue;
                    counts[layer.Kind] = counts.GetValueOrDefault(layer.Kind) + 1;
                    if (Kind is null || Kind == layer.Kind) found.Add(new(screen.Key, screen.Key, layer.Key, layer.Kind, Parts(layer.Name, look), note));
                }
                Add(screen.Key, [new(screen.Name, false)], found);
            }
        }
        (rows, kinds, Total) = (list, [.. counts.Select(one => (one.Key, one.Value))], total);
        // What was gone to stays the current one while it is still found
        var same = current is null ? null : list.Find(row => !row.Head && row.Same(current));
        if (same is null) shown = false;
        current = same ?? list.Find(row => !row.Head);
    }

    private string KindOf(ScreenView screen) => screen.Kind switch
    {
        ScreenKind.Popup => "popup",
        ScreenKind.Special => "special",
        _ => session.IsStart(screen.Key) ? "start" : "page"
    };

    // Null: not found. Otherwise the second line: what was found when the name does not say it.
    private IReadOnlyList<FoundPart>? Find(LayerView layer, string look)
    {
        foreach (string words in Words(layer))
            if (words != layer.Name && At(words, look) >= 0) return Parts(words, look);
        if (At(layer.Name, look) >= 0) return [];
        // People know a control by its number where the program gives one, else by its key
        var number = ControlBar.EditedNumber;
        string id = number is null ? layer.Key : NumberAt(layer, number.Path);
        return At(id, look) >= 0 ? [.. number is null ? Array.Empty<FoundPart>() : [new("ID ", false)], .. Parts(id, look)] : null;
    }

    private static IEnumerable<string> Words(LayerView layer) => DocumentRules.Roles
        .Select(role => ControlCatalog.TextField(layer.Kind, role)).OfType<string>().Distinct()
        .Select(field => LayerView.At(layer.ReadData, field)).OfType<string>().Select(words => words.ReplaceLineEndings(" "));

    internal static string NumberAt(LayerView layer, string path)
    {
        System.Text.Json.Nodes.JsonNode? at = layer.ReadData;
        foreach (string part in path.Split('.')) at = (at as System.Text.Json.Nodes.JsonObject)?[part];
        return at?.ToJsonString() ?? "";
    }

    private int At(string words, string look, int from = 0)
    {
        for (int at = from; (at = words.IndexOf(look, at, MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase)) >= 0; at++)
            if (!WholeWords || Edge(words, at - 1) && Edge(words, at + look.Length)) return at;
        return -1;
    }

    private static bool Edge(string words, int at) => at < 0 || at >= words.Length || !char.IsLetterOrDigit(words[at]);

    private IReadOnlyList<FoundPart> Parts(string words, string look)
    {
        var parts = new List<FoundPart>();
        int from = 0;
        for (int at; (at = At(words, look, from)) >= 0; from = at + look.Length)
        {
            if (at > from) parts.Add(new(words[from..at], false));
            parts.Add(new(words.Substring(at, look.Length), true));
        }
        if (from < words.Length) parts.Add(new(words[from..], false));
        return parts;
    }
}

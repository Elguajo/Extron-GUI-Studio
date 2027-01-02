using Editor.Core.Editing;
using Editor.Core.Model;
using System.Text.Json.Nodes;

namespace Editor.Core.Panels;

// What stands on the Control Panel (05-037): sections that follow the selection, as in Illustrator, and commands of the
// menu the user put there. The user orders them as Affinity's toolbar; Design and Logic have a set each. An item is a
// section's name or "command:" with a command's.
public static class ControlBar
{
    public const string CommandPrefix = "command:";

    // "id" and "ids": the numbers a device maker's format needs, where the program gives them
    private static string[] Design =>
        ["kinds", "similar", "fill", "text", "font", "radius", "range", "align", "toscreen", "gap", "same", "geometry", .. EditedNumber is null ? Array.Empty<string>() : ["id"], "order"];
    private static string[] Logic => ["behavior", "connect", "map", .. ProjectSetup.Current.Numbers.Count == 0 ? Array.Empty<string>() : ["ids"]];

    // The place, the size and the number stand on the right card at all times, so here they are only in the list (05-068)
    private static string[] UsualDesign => [.. Design.Where(section => section is not ("geometry" or "id"))];

    // The one a person sets
    public static NumberRule? EditedNumber => ProjectSetup.Current.Numbers.FirstOrDefault(rule => rule.Editable);

    // Every section of a mode, all that may be put on the panel
    public static IReadOnlyList<string> Sections(EditorMode mode) => mode == EditorMode.Design ? Design : Logic;

    // What the panel holds until the user changes it
    public static IReadOnlyList<string> Usual(EditorMode mode) => mode == EditorMode.Design ? UsualDesign : Logic;

    public static string? CommandOf(string item) => item.StartsWith(CommandPrefix, StringComparison.Ordinal) ? item[CommandPrefix.Length..] : null;

    // The user's items, or the usual ones. A name this version does not know (a settings file of another version, a
    // section of the other mode) is passed over; what is left of the order stays. Where the screen's background stood
    // before 05-063 the kinds stand now: without it that panel would be empty with nothing selected.
    public static IReadOnlyList<string> Items(IReadOnlyDictionary<string, List<string>> saved, EditorMode mode, Func<string, bool> commandExists) =>
        saved.GetValueOrDefault(mode.ToString()) is not { } items ? Usual(mode)
            : [.. items.Select(item => item == "screen" ? "kinds" : item).Where(item => item is not null && (CommandOf(item) is { } command ? commandExists(command) : Sections(mode).Contains(item))).Distinct()];

    // Puts an item before the one that stands at the index now; it moves there if it is on the panel already
    public static IReadOnlyList<string> Place(IReadOnlyList<string> items, string item, int index)
    {
        index = Math.Clamp(index, 0, items.Count);
        var placed = items.ToList();
        int from = placed.IndexOf(item);
        if (from >= 0)
        {
            placed.RemoveAt(from);
            if (from < index) index--;
        }
        placed.Insert(index, item);
        return placed;
    }

    public static IReadOnlyList<string> Without(IReadOnlyList<string> items, string item) => [.. items.Where(other => other != item)];

    // Which items stay when the window is too narrow for all: the least needed leave first, of equal ones the last. more is
    // the width of the button that opens the rest; it takes room only when something is behind it. A wide one gone may leave room for
    // smaller ones: they come back, the most needed first (05-042).
    public static IReadOnlyList<bool> Fit(IReadOnlyList<double> widths, IReadOnlyList<int> needs, double room, double more)
    {
        var stays = Enumerable.Repeat(true, widths.Count).ToArray();
        double taken = widths.Sum();
        if (taken <= room) return stays;
        foreach (int i in Enumerable.Range(0, widths.Count).OrderBy(i => needs[i]).ThenByDescending(i => i))
        {
            if (taken <= room - more) break;
            stays[i] = false;
            taken -= widths[i];
        }
        foreach (int i in Enumerable.Range(0, widths.Count).Where(i => !stays[i]).OrderByDescending(i => needs[i]).ThenBy(i => i))
        {
            if (taken + widths[i] > room - more) continue;
            stays[i] = true;
            taken += widths[i];
        }
        return stays;
    }
}

// A colour of the selection the panel can change: where it is and the word for it
public sealed record BarColor(string Path, string Word);

// What the panel's sections say of the selection, read once: a section asks for many values of what may be many layers.
// The values are the document's own, the same the right card shows.
public sealed class ControlBarModel(EditorSession session)
{
    private readonly IReadOnlyList<LayerView> layers = session.SelectedLayers;
    public bool One => layers.Count == 1;
    public bool Many => layers.Count > 1;

    // The kind all selected layers share; null for none or for different ones
    public ControlKind? Kind => SharedKind is { } key ? ControlCatalog.Find(key) : null;
    // What stands on the active screen: its layers by kind, in the order of the catalog, and how many there are in all
    public IReadOnlyList<(ControlKind Kind, int Count)> Kinds =>
        [.. ControlCatalog.All.Select(kind => (kind, OnScreen.Count(layer => layer.Kind == kind.Key))).Where(kind => kind.Item2 > 0)];
    public int LayerCount => OnScreen.Count;
    // How many layers would be selected by their look, the selected ones among them; the same number: no others look so
    public int SimilarCount => similar ??= session.Similar.Count;
    private int? similar;
    public bool MoreSimilar => SimilarCount > layers.Count;
    // Locked and hidden layers are not counted: a click on a kind does not take them
    private IReadOnlyList<LayerView> OnScreen => [.. session.Screen(session.ActiveScreen).Layers.Where(layer => layer.Free)];

    public string? SharedKind => layers is [var first, ..] && layers.All(layer => layer.Kind == first.Kind) ? first.Kind : null;

    // Whether a section has anything to say now
    public bool Shows(string section) => !session.Blank && section switch
    {
        "kinds" => layers.Count == 0,
        "fill" => Kind is { HasStates: false } && Colors().Count > 0,
        "text" => One && Has("text"),  // a button has one for each state: on the right card
        "font" => Has("font.size"),
        "radius" => Has("native.radius"),
        "range" => Has("min") && Has("max"),
        "similar" or "toscreen" or "geometry" or "order" => layers.Count > 0,
        "align" or "gap" or "same" => Many,
        "behavior" => layers.Count == 0 || session.LinkSources.Count > 0,
        "connect" => session.LinkSources.Count > 0,
        "map" => layers.Count == 0 && session.Screens.Count > 1,
        "id" => One && ControlBar.EditedNumber is { } number && Text(number.Path) is not null,
        "ids" => One || layers.Count == 0,
        _ => false
    };

    // How much a section is needed when there is no room for all. Several layers are arranged, so those tools come first
    // (05-057). X, Y, W and H stand on the right card too, so they give way early when the user has put them here.
    public int Need(string item) => item switch
    {
        "fill" or "behavior" => 8,
        "kinds" or "connect" or "map" => 7,
        "align" => 11,
        "gap" => 10,
        "similar" => 9,
        "toscreen" => Many ? 10 : 7,
        "geometry" => One ? 5 : 4,
        "font" => One ? 6 : 7,
        "range" or "same" or "id" or "ids" => 5,
        "text" => 4,
        "radius" => 3,
        "order" => Many ? 3 : 1,
        _ => 9  // a command the user put there
    };

    // The colours of the kind besides its states', as ControlCatalog describes them
    public IReadOnlyList<BarColor> Colors() => Kind is not { } kind ? [] :
        [.. kind.Card.Where(section => !section.Hidden).SelectMany(section => section.Rows.SelectMany(row => new[] { row.First, row.Second })
            .Where(field => field is { Rule: PropertyRule.Color } && !field.Path.StartsWith("states.", StringComparison.Ordinal) && Has(field.Path))
            .Select(field => new BarColor(field!.Path, field.Label is null ? section.Title + "Head" : field.Label + "Key")))];

    // Every selected layer has the property and it may be edited
    public bool Has(string path) => layers.Count > 0 &&
        layers.All(layer => ControlCatalog.Find(layer.Kind)?.Properties.ContainsKey(path) == true && At(layer.Properties, path) is not null);

    // The value the selected layers share as the document keeps it; null when they differ or have none
    public string? Text(string field)
    {
        string? shared = null;
        foreach (var layer in layers)
        {
            string? value = Value(layer, field);
            if (value is null || (shared is not null && value != shared)) return null;
            shared = value;
        }
        return shared;
    }

    private static string? Value(LayerView layer, string field) => field switch
    {
        "X" => Pixels.Text(layer.X),
        "Y" => Pixels.Text(layer.Y),
        "W" => Pixels.Text(layer.Width),
        "H" => Pixels.Text(layer.Height),
        _ => At(layer.Properties, field) switch
        {
            null => null,
            JsonValue text when text.TryGetValue(out string? words) => words,
            var node => node.ToJsonString()
        }
    };

    private static JsonNode? At(JsonObject data, string path)
    {
        JsonNode? node = data;
        foreach (string part in path.Split('.')) node = (node as JsonObject)?[part];
        return node;
    }

    // The colours the project already uses, the most used first: a panel keeps to a few
    public IReadOnlyList<string> ProjectColors(int most = 24)
    {
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        void Count(JsonNode? node)
        {
            if (node is JsonObject fields) foreach (var (_, inner) in fields) Count(inner);
            else if (node is JsonArray list) foreach (var inner in list) Count(inner);
            else if (node is JsonValue value && value.TryGetValue(out string? text) && text is ['#', ..] && text.Length is 7 or 9 && text.AsSpan(1).IndexOfAnyExcept(Hex) < 0)
                used[text] = used.GetValueOrDefault(text) + 1;
        }
        foreach (var screen in session.Screens)
        {
            Count(screen.Page);
            foreach (var layer in screen.Layers) Count(layer.ReadData);
        }
        return [.. used.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase).Take(most).Select(pair => pair.Key.ToUpperInvariant())];
    }

    private static readonly System.Buffers.SearchValues<char> Hex = System.Buffers.SearchValues.Create("0123456789abcdefABCDEF");
}

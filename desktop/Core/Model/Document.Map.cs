using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// The screens' places on the canvas (05-084): "place": [x, y] of a screen's page. Only the editor uses it, so a file
// without it is as before, an earlier version of the editor shows the row, and no panel gets it (ForPanel).
public sealed partial class Document
{
    public static ScreenPlace? PlaceOf(JsonNode? page) => page?[DocumentRules.Place] is JsonArray { Count: 2 } place ? new(place[0]!.GetValue<int>(), place[1]!.GetValue<int>()) : null;

    private static JsonArray Written(ScreenPlace place) => new(place.X, place.Y);

    // The screens as they stand now, by key: a row until one is moved
    public IReadOnlyDictionary<string, ScreenPlace> ScreenPlaces()
    {
        var shown = Shown(new Draft(this));
        return shown.Zip(ScreenMap.Places([.. shown.Select(screen => PlaceOf(screen.Page))], Size)).ToDictionary(pair => pair.First.Key, pair => pair.Second, StringComparer.Ordinal);
    }

    // The special screen stands on the canvas while it is on
    private List<DraftScreen> Shown(Draft draft) => frame[DocumentRules.Special]?["enabled"]?.GetValue<bool>() == false ? [.. draft.Screens.SkipLast(1)] : [.. draft.Screens];

    // One screen moves, the others stay where they are seen. Where it would run into another it stands beside it.
    public Document PlaceScreen(string key, int x, int y)
    {
        var now = ScreenPlaces();
        if (!now.TryGetValue(key, out var was)) throw new InvalidOperationException($"Unknown screen '{key}'.");
        var to = ScreenMap.Free([.. now.Where(pair => pair.Key != key).Select(pair => pair.Value)], new(x, y), Size);
        return to == was ? this : WithPlaces(now.ToDictionary(pair => pair.Key, pair => pair.Key == key ? to : pair.Value, StringComparer.Ordinal));
    }

    // All of them laid out by the links
    public Document ArrangeScreens()
    {
        var shown = Shown(new Draft(this));
        var places = ScreenMap.ByLinks(FlowScreens(shown), Behavior?.Links ?? [], Behavior?.StartPage ?? shown[0].Key, Size);
        var now = ScreenPlaces();
        return places.All(pair => now[pair.Key] == pair.Value) ? this : WithPlaces(places);
    }

    public ScreenFlow Flow() => new(FlowScreens(Shown(new Draft(this))), Behavior?.Links ?? [], Behavior?.StartPage ?? "");

    private List<FlowScreen> FlowScreens(List<DraftScreen> shown)
    {
        int pages = Behavior is null ? 1 : PageCount, popups = Behavior is null ? 0 : frame["popups"]!.AsArray().Count;
        return [.. shown.Select((screen, i) => new FlowScreen(screen.Key, i < pages ? ScreenKind.Page : i < pages + popups ? ScreenKind.Popup : ScreenKind.Special,
            [.. screen.Layers.Where(layer => ControlCatalog.RunsLinks(layer["kind"]?.GetValue<string>())).OrderBy(layer => Side(layer, 1)).ThenBy(layer => Side(layer, 0)).Select(LayerClip.KeyOf)]))];
    }

    private static double Side(JsonObject layer, int i) => layer["rect"] is JsonArray { Count: 4 } rect ? Pixels.Side(rect, i) : 0;

    private Document WithPlaces(IReadOnlyDictionary<string, ScreenPlace> places)
    {
        var draft = new Draft(this);
        foreach (var (key, place) in places) draft.Screen(key).EditPage()[DocumentRules.Place] = Written(place);
        return new Document(draft);
    }
}

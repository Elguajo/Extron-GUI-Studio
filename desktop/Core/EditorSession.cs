using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

public enum EditorMode { Design, Logic }
public enum ScreenKind { Page, Popup, Offline }

// What the canvas draws: a read-only copy of one layer or screen. Data is the layer's own JSON, cloned,
// so drawing can never change the document.
public sealed record LayerView(string Key, string Kind, string Name, int X, int Y, int Width, int Height, JsonObject Data)
{
    public bool Contains(double x, double y) => x >= X && y >= Y && x < X + Width && y < Y + Height;

    // Lists and screen readers show the layer by its name.
    public override string ToString() => Name;
}

public sealed record BehaviorStep(ControlEvent Event, StudioAction Action, string Target);

// Page is the screen's own record (key, name, objectId, background), cloned as a layer's Data is.
public sealed record ScreenView(string Key, string Name, ScreenKind Kind, string? Background, IReadOnlyList<LayerView> Layers, JsonObject Page);

// The editor's state over one document: mode, selection, the screen shown in Design and the Try run.
// As in PopkaStudio (stage.js): Edit shows one screen, Map all screens and the links; in Studio these are
// Design and Logic, and Try is a run from either that leaves the document untouched and returns to the mode.
public sealed class EditorSession
{
    private BehaviorGraph.PreviewSession? preview;
    private readonly Dictionary<string, double> sliders = new(StringComparer.Ordinal);
    private string? tryPage;

    public StudioDocument Document { get; }
    public IReadOnlyList<ScreenView> Screens { get; }
    public EditorMode Mode { get; private set; }
    public string? Selection { get; private set; }
    public string ActiveScreen { get; private set; }
    public bool Trying => tryPage is not null;
    public string? Pressed { get; private set; }
    public event Action? Changed;

    public EditorSession(StudioDocument document)
    {
        Document = document;
        Screens = Read(document.Snapshot());
        ActiveScreen = document.Behavior?.StartPage ?? Screens[0].Key;
    }

    public PanelSize Size => Document.Size;

    public ScreenView Screen(string key) => Screens.First(screen => screen.Key == key);

    public ScreenView? OwnerOf(string layerKey) => Screens.FirstOrDefault(screen => screen.Layers.Any(layer => layer.Key == layerKey));

    public LayerView? Layer(string? key) => key is null ? null : Screens.SelectMany(screen => screen.Layers).FirstOrDefault(layer => layer.Key == key);

    // The front layer is the last one, so the search goes from the end (PopkaStudio picks the topmost too).
    public static string? HitTest(ScreenView screen, double x, double y) =>
        screen.Layers.LastOrDefault(layer => layer.Contains(x, y))?.Key;

    public void Select(string? key)
    {
        if (key is not null) ActiveScreen = (OwnerOf(key) ?? throw new InvalidOperationException($"Unknown layer '{key}'.")).Key;
        Selection = key;
        Notify();
    }

    public void ShowScreen(string key)
    {
        _ = Screen(key);
        ActiveScreen = key;
        if (Selection is not null && OwnerOf(Selection)?.Key != key) Selection = null;
        Notify();
    }

    // Changing the mode keeps the selected layer (user decision of 18.12.2026); it also ends Try.
    public void SetMode(EditorMode mode)
    {
        StopTryCore();
        Mode = mode;
        Notify();
    }

    // What the button does, in document order: Design shows it as "Press → Audio"; actions are edited only in Logic.
    // The words are the window's (its language), the core gives the facts.
    public IReadOnlyList<BehaviorStep> BehaviorOf(string key)
    {
        if (Document.Behavior is not { } graph) return [];
        string Name(string screen) => Screens.FirstOrDefault(s => s.Key == screen)?.Name ?? screen;
        return graph.Links.Where(link => link.Source == key)
            .Select(link => new BehaviorStep(link.Event, link.Action, Name(link.Target))).ToList();
    }

    // The links that open or close this screen, in document order: the right card shows them with nothing selected
    public IReadOnlyList<VisualLink> LinksTo(string screen) =>
        Document.Behavior is { } graph ? graph.Links.Where(link => link.Target == screen).ToList() : [];

    public string? StartPage => Document.Behavior?.StartPage;

    // ---------- Try ----------

    public string? TryPage => tryPage;
    public string? TryPopup => preview?.Popup;

    // Try starts on the page shown (a popup or the Offline Page: on the start page), as PopkaStudio runs the screen
    // that Edit has in place. A document with broken links does not start, as BehaviorGraph requires.
    public void StartTry()
    {
        var start = Screen(ActiveScreen).Kind == ScreenKind.Page ? ActiveScreen : Document.Behavior?.StartPage ?? Screens[0].Key;
        preview = Document.Behavior?.StartPreview(start);
        tryPage = preview?.Page ?? start;
        Pressed = null;
        sliders.Clear();
        Notify();
    }

    public void StopTry()
    {
        StopTryCore();
        Notify();
    }

    private void StopTryCore()
    {
        preview = null;
        tryPage = null;
        Pressed = null;
        sliders.Clear();
    }

    // What Try shows from the front: the popup over the page.
    private IEnumerable<ScreenView> TryStack()
    {
        if (TryPopup is { } popup) yield return Screen(popup);
        if (tryPage is { } page) yield return Screen(page);
    }

    // A finger down at panel coordinates: a button goes Pressed and runs its Press links, a slider takes the value.
    public void TryPress(double x, double y)
    {
        if (!Trying) return;
        foreach (var screen in TryStack())
        {
            if (HitTest(screen, x, y) is not { } key) continue;
            var layer = Layer(key)!;
            if (layer.Kind == "button")
            {
                Pressed = key;
                Dispatch(key, ControlEvent.Press);
            }
            else if (layer.Kind == "slider")
            {
                Pressed = key;
                SetSlider(layer, x, y);
            }
            break;
        }
        Notify();
    }

    public void TryMove(double x, double y)
    {
        if (Layer(Pressed) is { Kind: "slider" } layer)
        {
            SetSlider(layer, x, y);
            Notify();
        }
    }

    public void TryRelease()
    {
        if (Pressed is { } key && Layer(key)?.Kind == "button") Dispatch(key, ControlEvent.Release);
        Pressed = null;
        Notify();
    }

    // Slider position 0–1; before Try touches it the slider stands in the middle.
    public double SliderValue(string key) => sliders.TryGetValue(key, out var value) ? value : 0.5;

    private void SetSlider(LayerView layer, double x, double y)
    {
        string orientation = layer.Data["orientation"]?.GetValue<string>() ?? "left-to-right";
        double t = orientation switch
        {
            "right-to-left" => 1 - (x - layer.X) / layer.Width,
            "bottom-to-top" => 1 - (y - layer.Y) / layer.Height,
            "top-to-bottom" => (y - layer.Y) / layer.Height,
            _ => (x - layer.X) / layer.Width
        };
        sliders[layer.Key] = Math.Clamp(t, 0, 1);
    }

    private void Dispatch(string key, ControlEvent trigger)
    {
        if (preview is null || !preview.Dispatch(key, trigger)) return;
        if (preview.Page != tryPage) Pressed = null;
        tryPage = preview.Page;
    }

    private void Notify() => Changed?.Invoke();

    // ---------- Reading the document ----------

    private static List<ScreenView> Read(JsonObject data)
    {
        if (!data.ContainsKey("pages")) return [ReadScreen(data, ScreenKind.Page)];
        var screens = data["pages"]!.AsArray().Select(s => ReadScreen(s!.AsObject(), ScreenKind.Page))
            .Concat(data["popups"]!.AsArray().Select(s => ReadScreen(s!.AsObject(), ScreenKind.Popup))).ToList();
        if (data["offline"] is JsonObject offline && offline["enabled"]?.GetValue<bool>() == true)
            screens.Add(ReadScreen(offline, ScreenKind.Offline));
        return screens;
    }

    private static ScreenView ReadScreen(JsonObject screen, ScreenKind kind)
    {
        var page = screen["page"]!.AsObject();
        var layers = screen["layers"]!.AsArray().Select(node =>
        {
            var layer = node!.AsObject();
            var rect = layer["rect"]?.AsArray().Select(v => v!.GetValue<int>()).ToArray() ?? [0, 0, 0, 0];
            return new LayerView(layer["key"]!.GetValue<string>(), layer["kind"]?.GetValue<string>() ?? "",
                layer["name"]?.GetValue<string>() ?? "", rect[0], rect[1], rect[2], rect[3], layer.DeepClone().AsObject());
        }).ToList();
        return new ScreenView(page["key"]!.GetValue<string>(), page["name"]?.GetValue<string>() ?? "", kind,
            page["background"]?.GetValue<string>(), layers.AsReadOnly(), page.DeepClone().AsObject());
    }
}

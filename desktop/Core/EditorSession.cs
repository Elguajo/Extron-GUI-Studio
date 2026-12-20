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
    private readonly EditHistory history;

    public StudioDocument Document => history.Current;
    public IReadOnlyList<ScreenView> Screens { get; private set; }
    public EditorMode Mode { get; private set; }
    public string? Selection { get; private set; }
    public string ActiveScreen { get; private set; }
    public bool Trying => tryPage is not null;
    public string? Pressed { get; private set; }
    public event Action? Changed;

    public EditorSession(StudioDocument document, TimeProvider? clock = null)
    {
        history = new EditHistory(document, clock);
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

    // ---------- Editing (05-003) ----------

    // Layers are moved and resized in Design only: Logic moves screens and links (PopkaStudio's Map), Try is a run
    // that leaves the document as it was.
    public bool CanEdit => Mode == EditorMode.Design && !Trying;
    public bool CanUndo => history.CanUndo;
    public bool CanRedo => history.CanRedo;

    public PixelRect RectOf(string key) => Layer(key) is { } layer
        ? new PixelRect(layer.X, layer.Y, layer.Width, layer.Height)
        : throw new InvalidOperationException($"Unknown layer '{key}'.");

    // A drag is one gesture: every SetRect inside it lands in one undo step, and a drag back to the start leaves none.
    public void BeginGesture()
    {
        RequireEdit();
        history.BeginGesture();
    }

    public void EndGesture()
    {
        history.EndGesture();
        Notify();
    }

    // seriesKey joins edits made within 1.5 s into one step, as PopkaStudio's change(fn, { key: id + 'nudge' }).
    public void SetRect(string key, PixelRect rect, string? seriesKey = null)
    {
        RequireEdit();
        if (RectOf(key) == rect) return;
        Commit(history.Apply(document => document.WithRect(key, rect), seriesKey));
    }

    public string AddLayer(string kind, PixelRect rect)
    {
        RequireEdit();
        var added = Document.AddLayer(ActiveScreen, kind, rect);
        Selection = added.Key;
        Commit(history.Apply(_ => added.Document));
        return added.Key;
    }

    public void AddScreen(bool popup)
    {
        RequireEdit();
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        string prefix = popup ? "Popup" : "Page";
        int n = Enumerable.Range(1, int.MaxValue - 1).First(n => !Screens.Any(s => string.Equals(s.Name, $"{prefix} {n}", StringComparison.OrdinalIgnoreCase)));
        var added = popup ? document.AddPopup($"{prefix} {n}") : document.AddPage($"{prefix} {n}");
        Selection = null;
        ActiveScreen = added.Key;
        Commit(history.Apply(_ => added.Document));
    }

    public void EditProperty(string key, string field, string value, bool screen = false)
    {
        RequireEdit();
        if (!screen && field is "X" or "Y" or "W" or "H")
        {
            if (!int.TryParse(value, out int pixels)) throw new InvalidOperationException("Enter a whole number of pixels.");
            var rect = RectOf(key);
            SetRect(key, field switch { "X" => rect with { X = pixels }, "Y" => rect with { Y = pixels }, "W" => rect with { Width = pixels }, _ => rect with { Height = pixels } });
            return;
        }
        Commit(history.Apply(d => d.WithProperty(key, field, value, screen)));
    }

    public void DuplicateSelection()
    {
        RequireEdit();
        if (Selection is not { } key) return;
        var copy = Document.DuplicateLayer(key);
        Selection = copy.Key;
        Commit(history.Apply(_ => copy.Document));
    }

    public void DeleteSelection()
    {
        RequireEdit();
        if (Selection is not { } key) return;
        Commit(history.Apply(d => d.DeleteLayer(key)));
    }

    public void ReorderSelection(bool up)
    {
        RequireEdit();
        if (Selection is not { } key) return;
        var layers = Screen(ActiveScreen).Layers;
        int index = layers.ToList().FindIndex(l => l.Key == key), target = index + (up ? 1 : -1);
        if (target >= 0 && target < layers.Count) Commit(history.Apply(d => d.ReorderLayer(key, layers[target].Key, up)));
    }

    public void SetStartPage()
    {
        RequireEdit();
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        Commit(history.Apply(_ => document.WithStartPage(ActiveScreen)));
    }

    public void ToggleOfflinePage()
    {
        RequireEdit();
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        Commit(history.Apply(_ => document.WithOfflinePage(!Screens.Any(s => s.Kind == ScreenKind.Offline))));
    }

    public void CreateLink(string source, string target)
    {
        if (Trying || Mode != EditorMode.Logic || Layer(source)?.Kind != "button" || Screen(target).Kind == ScreenKind.Offline)
            throw new InvalidOperationException("Choose a button and a page or popup in Logic.");
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        var links = document.Behavior!.Links;
        var action = Screen(target).Kind == ScreenKind.Popup ? StudioAction.ShowPopup : StudioAction.Navigate;
        if (links.Any(l => l.Source == source && l.Target == target && l.Action == action && l.Event == ControlEvent.Press)) return;
        string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"link-{n}").First(k => !links.Any(l => l.Key == k) && Layer(k) is null && !Screens.Any(s => s.Key == k));
        Commit(history.Apply(_ => document.WithLinks([.. links, new VisualLink(key, source, ControlEvent.Press, action, target)])));
    }

    public void EditLink(string key, ControlEvent? trigger, StudioAction? action = null)
    {
        if (Trying || Mode != EditorMode.Logic || Document.Behavior is not { } graph) return;
        Commit(history.Apply(d => d.WithLinks(trigger is null ? graph.Links.Where(l => l.Key != key) :
            graph.Links.Select(l => l.Key == key ? l with { Event = trigger.Value, Action = action ?? l.Action } : l))));
    }

    // The arrow keys: 1 px, with Shift 10 px (PopkaStudio main.js); presses in a row are one step.
    public void Nudge(int dx, int dy)
    {
        if (Selection is not { } key) return;
        var rect = RectOf(key);
        SetRect(key, rect with { X = rect.X + dx, Y = rect.Y + dy }, key + "nudge");
    }

    public bool Undo()
    {
        if (Trying || !history.Undo()) return false;
        Commit(history.Current);
        return true;
    }

    public bool Redo()
    {
        if (Trying || !history.Redo()) return false;
        Commit(history.Current);
        return true;
    }

    private void RequireEdit()
    {
        if (!CanEdit) throw new InvalidOperationException("Layers are moved and resized in Design, not in Logic or Try.");
    }

    // The canvas reads the document again; the selection and the screen stay while their keys exist (an undo of
    // a copy may take the selected layer away).
    private void Commit(StudioDocument document)
    {
        Screens = Read(document.Snapshot());
        if (!Screens.Any(screen => screen.Key == ActiveScreen)) ActiveScreen = document.Behavior?.StartPage ?? Screens[0].Key;
        if (Selection is not null)
        {
            if (OwnerOf(Selection) is { } owner) ActiveScreen = owner.Key;
            else Selection = null;
        }
        Notify();
    }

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

using Editor.Core.Model;
using System.Text.Json.Nodes;

namespace Editor.Core.Editing;

public enum EditorMode { Design, Logic }

// What the canvas draws: a read-only copy of one layer or screen. Data is the layer's own JSON, cloned,
// so drawing can never change the document.
public sealed record LayerView(string Key, string Kind, string Name, double X, double Y, double Width, double Height, JsonObject Data)
{
    private readonly JsonObject supplied = Data;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LayerView, JsonObject> Copies = new();

    // The public view still owns a detached copy. Internal readers can use the checked source
    // until a caller requests that copy, avoiding a second full layer clone on every move.
    public JsonObject Data
    {
        get => Source is null && !Translated ? supplied : Copies.GetValue(this, view =>
        {
            var data = view.supplied.DeepClone().AsObject();
            if (view.Translated) data["rect"] = Pixels.Write(view.Rect);
            return data;
        });
        init => (supplied, Look) = (value, new());
    }
    internal bool Translated { get; init; }
    internal JsonObject ReadData => Translated ? Data : Properties;
    // Appearance and control properties only. Position comes from Rect.
    internal JsonObject Properties => Copies.TryGetValue(this, out var copy) ? copy : supplied;

    // The same object as long as nothing but the layer's place has changed (05-019)
    internal Appearance Look { get; init; } = new();

    // The document's own record that Data is a copy of: the same one in a later version means the layer did not change
    internal JsonObject? Source { get; init; }

    public PixelRect Rect => new(X, Y, Width, Height);

    // For the work in the editor (05-071). Free: the canvas can take it
    public bool Locked { get; } = DocumentRules.Is(Data, DocumentRules.Locked);
    public bool Hidden { get; } = DocumentRules.Is(Data, DocumentRules.Hidden);
    public bool Free => !Locked && !Hidden;
    // The layers of a screen with the same one are taken together (05-076)
    public string? Group { get; } = DocumentRules.GroupOf(Data);
    public string? GroupName { get; } = DocumentRules.GroupNameOf(Data);

    public bool Contains(double x, double y) => x >= X && y >= Y && x < X + Width && y < Y + Height;

    // A number of the layer's Data: one read from a file comes as any number, one the editor wrote as an int, which
    // JsonValue does not give as a double.
    public static double? Number(JsonNode? node) => node is not JsonValue value ? null
        : value.TryGetValue<double>(out double number) ? number : value.TryGetValue<int>(out int whole) ? whole : null;

    // A text of the layer by its path: "states.normal.text"
    internal static string? At(JsonObject data, string path) =>
        path.Split('.').Aggregate((JsonNode?)data, (at, part) => (at as JsonObject)?[part]) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    // Lists and screen readers show the layer by its name.
    public override string ToString() => Name;
}

// What was found out about the look of a layer, kept through its moves: a group is moved many times for each time its
// colours and texts change, and reading them again took more than the move itself (05-019).
internal sealed class Appearance
{
    // What the canvas prepared to draw the layer with
    public object? Drawn { get; set; }

    // The number beside its name in the list of layers, empty without one: reading it for a whole page at every switch
    // of pages took as long as the switch itself (05-145)
    public string? Number { get; set; }

    private int? hash;
    // One that was compared and looks the same, always an earlier one: each edit gives its layer a new look, and nothing
    // may go on holding those of the versions between
    private Appearance? alike;
    private static long made;
    private readonly long number = Interlocked.Increment(ref made);

    private Appearance First
    {
        get
        {
            if (alike is null) return this;
            var first = alike;
            while (first.alike is { } next) first = next;
            // All on the way point at it now, so the next time it is one step
            for (var one = this; one != first;)
            {
                var next = one.alike!;
                one.alike = first;
                one = next;
            }
            return first;
        }
    }

    // Document.LookAlike, which two looks are asked only once and only when they may be the same
    public static bool Alike(LayerView one, LayerView other)
    {
        if (!string.Equals(one.Kind, other.Kind, StringComparison.OrdinalIgnoreCase)) return false;
        Appearance a = one.Look.First, b = other.Look.First;
        if (ReferenceEquals(a, b)) return true;
        a.hash ??= Document.LookHash(one.ReadData);
        b.hash ??= Document.LookHash(other.ReadData);
        if (a.hash != b.hash || !Document.LookAlike(one.ReadData, other.ReadData)) return false;
        if (a.number < b.number) b.alike = a;
        else a.alike = b;
        return true;
    }
}

public sealed record BehaviorStep(ControlEvent Event, LinkAction Action, string Target);

// Page is the screen's own record (key, name, background), cloned as a layer's Data is.
public sealed record ScreenView(string Key, string Name, ScreenKind Kind, string? Background, IReadOnlyList<LayerView> Layers, JsonObject Page)
{
    // The document's own list of the layers, as a layer's Source
    internal IReadOnlyList<JsonObject>? Source { get; init; }
}

// Design and Logic share all screens. ActiveScreen drives the side panels and the entry point to Try.
// Try runs from either mode without changing the document.
public sealed partial class EditorSession
{
    private TryRun? run;
    private readonly TimeProvider? clock;
    private EditHistory history;
    private Document first;   // what the history began with
    private bool fromBlank;         // the panel was chosen here, so the step before the first one is the empty canvas
    private IReadOnlyList<string> selected = [];
    private HashSet<string> selectedSet = [];
    // The copies just made, while they stay selected: the next copy repeats their way from the originals (05-070)
    private (string Screen, PixelRect From, IReadOnlyList<string> Copies)? lastCopy;

    public Document Document => history.Current;
    public IReadOnlyList<ScreenView> Screens { get; private set; }
    public EditorMode Mode { get; private set; }
    // The selected layers of one screen in the order they were chosen. Selection is the main one, the last chosen:
    // the inspector's head, the drag and the links take it, as before with a single layer.
    public IReadOnlyList<string> Selected
    {
        get => selected;
        private set => Take(value, value);
    }

    // order: the same layers as they came in, before the main one was put last
    private void Take(IReadOnlyList<string> value, IReadOnlyCollection<string> order)
    {
        var shownFor = selectedSet;
        selected = value;
        selectedSet = value.ToHashSet(StringComparer.Ordinal);
        if (lastCopy is { } last && !selectedSet.SetEquals(last.Copies)) lastCopy = null;
        selectedLink = chosenScreen = null;
        marked = [];
        if (selectedSet.SetEquals(shownFor)) return;
        ShownState = DocumentRules.Roles[0];
        chosen = [.. chosen.Where(selectedSet.Contains), .. order.Where(key => !shownFor.Contains(key)).Distinct(StringComparer.Ordinal)];
        if (keyObject is not null && (value.Count < 2 || !selectedSet.Contains(keyObject))) keyObject = null;
    }

    public string? Selection => Selected.Count == 0 ? null : Selected[^1];

    // The same layers in the order they came in. Selected is no help there: the layer held leads it (05-136).
    private IReadOnlyList<string> chosen = [];
    private string? keyObject;
    // The one of several selected layers that stays while the others are arranged by it (05-136), as Illustrator's key
    // object. It is the selection's, not the document's: no file has it, and Undo does not bring it back.
    public string? KeyObject => CanEdit ? keyObject : null;
    // Whose size the others take
    public string? SizeSample => KeyObject ?? (chosen.Count == 0 ? null : chosen[0]);

    public bool CanBeKeyObject(string? key) => CanEdit && key is not null && Selected.Count > 1 && IsSelected(key);

    // The same one again: none
    public void ToggleKeyObject(string key)
    {
        if (!CanBeKeyObject(key)) return;
        keyObject = keyObject == key ? null : key;
        Notify();
    }

    public string ActiveScreen { get; private set; }
    public bool Trying => run is not null;
    // An empty canvas (05-054): a new project whose touch panel is not chosen yet, as a new Figma file before its first
    // frame. A document always has a panel, so the one held here only stands in, and nothing shows it.
    public bool Blank { get; private set; }
    // Something was done after the start, for a project with no file to compare with
    public bool Edited => !Blank && !Document.SameAs(first);
    public event Action? Changed;

    // The state the selected buttons are drawn in (05-079). A way to look, not an edit: it is not in the document, the
    // history or a file. Another selection, Logic and Try bring Normal back. Told apart from Changed, so that a field
    // that shows its state as it is entered does not renew the panels under the typing.
    public string ShownState { get; private set; } = DocumentRules.Roles[0];
    public event Action? StateShown;

    public void ShowState(string role)
    {
        if (!DocumentRules.Roles.Contains(role)) throw new InvalidOperationException($"Unknown state '{role}'.");
        if (ShownState == role || !CanEdit || !SelectedLayers.Any(layer => ControlCatalog.Find(layer.Kind) is { HasStates: true })) return;
        ShownState = role;
        StateShown?.Invoke();
    }

    // The state a button is drawn in: the finger's in Try, the shown one in Design
    public string StateOf(string key) => Trying ? Pressed == key ? "pressed" : DocumentRules.Roles[0]
        : IsSelected(key) ? ShownState : DocumentRules.Roles[0];

    public EditorSession(Document document, TimeProvider? clock = null)
    {
        this.clock = clock;
        first = document;
        history = new EditHistory(document, clock);
        Screens = Read(document, []);
        BeforeMoves = document;
        ActiveScreen = document.Behavior?.StartPage ?? Screens[0].Key;
    }

    public static EditorSession Empty(TimeProvider? clock = null) =>
        new(Document.Create(Document.Presets.Keys.First(), "Untitled"), clock) { Blank = true };

    // The canvas gets its panel and first page. Undo takes both away again, as Figma's undo a frame.
    public void ChoosePreset(string preset, string name) => Begin(() => Document.Create(preset, name));

    // Or a size of its own, drawn on the empty canvas
    public void ChooseCanvas(CanvasSize size, string name) => Begin(() => Document.Create(size, name));

    // A drawn canvas gets its touch panel later
    public void SetPreset(string preset)
    {
        RequireEdit();
        Commit(history.Apply(d => d.WithPreset(preset)));
    }

    // Or another size of its own
    public void SetCanvasSize(CanvasSize size)
    {
        RequireEdit();
        Commit(history.Apply(d => d.WithCanvasSize(size)));
    }

    private void Begin(Func<Document> create)
    {
        if (!Blank) throw new InvalidOperationException("The project has its canvas already.");
        cutBindings = null;
        first = create();
        history = new EditHistory(first, clock);
        (Blank, fromBlank) = (false, true);
        ActiveScreen = first.Behavior!.StartPage;
        Commit(first);
    }

    // The project got its file: the name is the file's in every step, and there is no way back to the empty canvas.
    public void Settle(string name)
    {
        if (Blank) throw new InvalidOperationException("An empty canvas has nothing to keep.");
        fromBlank = false;
        first = first.WithName(name);
        history.Rename(name);
        Commit(history.Current);
    }

    public CanvasSize Size => Document.Size;

    public ScreenView Screen(string key) => Screens.First(screen => screen.Key == key);

    // Where every screen stands on the canvas (05-084)
    public IReadOnlyDictionary<string, ScreenPlace> Places
    {
        get
        {
            if (!ReferenceEquals(placedFor, Screens))
                (placedFor, places) = (Screens, Screens.Zip(ScreenMap.Places([.. Screens.Select(screen => Document.PlaceOf(screen.Page))], Size))
                    .ToDictionary(pair => pair.First.Key, pair => pair.Second, StringComparer.Ordinal));
            return places;
        }
    }
    private IReadOnlyList<ScreenView>? placedFor;
    private IReadOnlyDictionary<string, ScreenPlace> places = new Dictionary<string, ScreenPlace>();

    public ScreenView? OwnerOf(string layerKey) => Screens.FirstOrDefault(screen => screen.Layers.Any(layer => layer.Key == layerKey));

    public LayerView? Layer(string? key) => key is null ? null : Screens.SelectMany(screen => screen.Layers).FirstOrDefault(layer => layer.Key == key);

    // The front layer is the last one, so the search goes from the end (PopkaStudio picks the topmost too).
    // A hidden layer is not there, for a finger in Try too.
    public static string? HitTest(ScreenView screen, double x, double y, bool locked = true) =>
        screen.Layers.LastOrDefault(layer => layer.Contains(x, y) && !layer.Hidden && (locked || !layer.Locked))?.Key;

    // What the mouse takes: in Design it passes over a locked layer to the one behind it. Logic takes it, for its links.
    public string? PickAt(ScreenView screen, double x, double y) => HitTest(screen, x, y, locked: Mode == EditorMode.Logic);

    // All that lies at a point, the front one first. A locked layer too: the canvas menu is where it can be taken (05-134).
    public static IReadOnlyList<LayerView> LayersAt(ScreenView screen, double x, double y) =>
        [.. screen.Layers.Reverse().Where(layer => !layer.Hidden && layer.Contains(x, y))];

    public void Select(string? key)
    {
        if (key is not null) ActiveScreen = (OwnerOf(key) ?? throw new InvalidOperationException($"Unknown layer '{key}'.")).Key;
        Selected = key is null ? [] : [key];
        Notify();
    }

    public bool IsSelected(string key) => selectedSet.Contains(key);

    // Several layers at once (the marquee, a range in the list, Ctrl+A). They share a screen: a group moves, lines up
    // and is stacked within one GDL page. main becomes the main layer. The same selection again notifies nobody.
    public void SelectMany(IReadOnlyCollection<string> keys, string? main = null)
    {
        if (main is not null && !keys.Contains(main)) throw new InvalidOperationException($"Layer '{main}' is not in the selection.");
        var next = keys.Where(key => key != main).Distinct(StringComparer.Ordinal).ToList();
        if (main is not null) next.Add(main);
        if (next.SequenceEqual(Selected) && selectedLink is null) return;
        if (next.Count > 0)
        {
            var owner = OwnerOf(next[^1]) ?? throw new InvalidOperationException($"Unknown layer '{next[^1]}'.");
            var there = owner.Layers.Select(layer => layer.Key).ToHashSet(StringComparer.Ordinal);
            if (next.Find(key => !there.Contains(key)) is { } stray)
                throw new InvalidOperationException($"Layer '{stray}' is not on '{owner.Name}'.");
            ActiveScreen = owner.Key;
        }
        Take(next, keys);
        Notify();
    }

    // Layers taken at once, by a frame, a group or Select all, have no first one: the top left of them counts as it (05-136)
    public void SelectTogether(IReadOnlyCollection<string> keys, string? main = null)
    {
        var added = keys.Where(key => !IsSelected(key)).ToHashSet(StringComparer.Ordinal);
        if (added.Count < 2) { SelectMany(keys, main); return; }
        var layers = (OwnerOf(added.First()) ?? throw new InvalidOperationException($"Unknown layer '{added.First()}'.")).Layers.Where(layer => added.Contains(layer.Key)).ToList();
        // A layer of another screen stays among them for SelectMany to refuse
        var known = LayerGeometry.Lines([.. layers.Select(layer => layer.Rect)]).SelectMany(line => line).Select(i => layers[i].Key).ToList();
        SelectMany([.. keys.Where(IsSelected), .. known, .. added.Except(known)], main ?? keys.Last());
    }

    // Shift+click: adds the layer or takes it out. A layer of another screen starts a new selection there.
    public void ToggleSelection(string key)
    {
        if (IsSelected(key)) SelectMany(Selected.Where(other => other != key).ToList());
        else if (Selection is null || OwnerOf(key)?.Key != OwnerOf(Selection)?.Key) Select(key);
        else SelectMany([.. Selected, key], key);
    }

    // Every layer of the active screen the canvas can take, or every one of a kind (05-063). The main layer stays main while it is among them.
    public void SelectAll(string? kind = null)
    {
        var keys = Screen(ActiveScreen).Layers.Where(layer => layer.Free && (kind is null || layer.Kind == kind)).Select(layer => layer.Key).ToList();
        if (keys.Count > 0) SelectTogether(keys, Selection is { } main && keys.Contains(main) ? main : keys[^1]);
    }

    // The layers of the screen that look as a selected one does, those among them (05-068), as Illustrator's Select Similar.
    // Several different ones selected: what looks like any of them.
    public IReadOnlyList<string> Similar
    {
        get
        {
            if (!CanEdit || Selection is null) return [];
            if (similar is { } kept && ReferenceEquals(kept.Document, Document) && ReferenceEquals(kept.Selection, Selected))
                return kept.Keys;
            var layers = OwnerOf(Selection)!.Layers;
            // No unselected eligible layer means there is nothing to compare.
            if (!layers.Any(layer => layer.Free && !IsSelected(layer.Key)))
                return KeepSimilar([.. layers.Where(layer => IsSelected(layer.Key)).Select(layer => layer.Key)]);
            var looks = new List<LayerView>();  // one of each: a hundred equal buttons are compared as one
            foreach (var layer in SelectedLayers) if (!looks.Exists(one => Appearance.Alike(one, layer))) looks.Add(layer);
            return KeepSimilar([.. layers.Where(layer => IsSelected(layer.Key) || layer.Free && looks.Exists(one => Appearance.Alike(one, layer))).Select(layer => layer.Key)]);
        }
    }

    private (Document Document, IReadOnlyList<string> Selection, IReadOnlyList<string> Keys)? similar;

    private IReadOnlyList<string> KeepSimilar(IReadOnlyList<string> keys)
    {
        var kept = Array.AsReadOnly(keys.ToArray());
        similar = (Document, Selected, kept);
        return kept;
    }

    public void SelectSimilar()
    {
        var keys = Similar;
        if (keys.Count > Selected.Count) SelectTogether(keys, Selection);
    }

    // The selected layers back to front, and the frame around them all
    public IReadOnlyList<LayerView> SelectedLayers => Now.Layers;

    public PixelRect? SelectionBounds => Selected.Count == 0 ? null : Now.Bounds;

    // What is asked of the selection many times for one picture of the window: every button of the panels asks whether it
    // can run, and each answer went through all the selected layers (05-019). Kept while the screens and the selection
    // are the same objects; an edit and a new selection always bring new ones.
    private sealed class Picked(IReadOnlyList<ScreenView> screens, IReadOnlyList<string> keys, IReadOnlyList<LayerView> layers)
    {
        private readonly (double? Same, bool Any)?[] gaps = new (double?, bool)?[2];
        public bool Of(IReadOnlyList<ScreenView> screensNow, IReadOnlyList<string> keysNow) => ReferenceEquals(screens, screensNow) && ReferenceEquals(keys, keysNow);
        public IReadOnlyList<LayerView> Layers => layers;
        public PixelRect[] Rects { get; } = [.. layers.Select(layer => layer.Rect)];
        public PixelRect? Bounds => bounds ??= LayerGeometry.Bounds(Rects);
        private PixelRect? bounds;
        public bool Locked { get; } = layers.Any(layer => layer.Locked);
        public (double? Same, bool Any) Gaps(LayerAxis axis) => gaps[(int)axis] ??= LayerGeometry.Gaps(Rects, axis);
        // The same layers moved together: the gaps between them stay
        public void Moved(Picked before) => before.gaps.CopyTo(gaps, 0);
    }

    private Picked? picked;

    private Picked Now
    {
        get
        {
            if (picked?.Of(Screens, Selected) == true) return picked;
            var owner = Selection is null ? null : OwnerOf(Selection);
            LayerView[] layers = owner is null ? [] : [.. owner.Layers.Where(layer => IsSelected(layer.Key))];
            return picked = new(Screens, Selected, Array.AsReadOnly(layers));
        }
    }

    public void ShowScreen(string key)
    {
        _ = Screen(key);
        ActiveScreen = key;
        // In Logic the screen itself is chosen then, and its links stand out
        if (Selection is not null && (Mode == EditorMode.Logic || OwnerOf(Selection)?.Key != key)) Selected = [];
        chosenScreen = Mode == EditorMode.Logic ? key : null;
        Notify();
    }

    // Changing the mode keeps the selected layer (user decision of 18.12.2026); it also ends Try.
    public void SetMode(EditorMode mode)
    {
        if (Blank) return;
        run = null;
        ShownState = DocumentRules.Roles[0];
        Mode = mode;
        selectedLink = chosenScreen = null;
        Notify();
    }

    // What the button does, in document order: Design shows it as "Press → Audio"; actions are edited only in Logic.
    // The words are the window's (its language), the core gives the facts.
    public IReadOnlyList<BehaviorStep> BehaviorOf(string key) => LinksFrom(key).Select(StepOf).ToList();

    public BehaviorStep StepOf(VisualLink link) =>
        new(link.Event, link.Action, Screens.FirstOrDefault(screen => screen.Key == link.Target)?.Name ?? link.Target);

    public IReadOnlyList<VisualLink> LinksFrom(string button) =>
        Document.Behavior is { } graph ? graph.Links.Where(link => link.Source == button).ToList() : [];

    // The links that open or close this screen, in document order: the right card shows them with nothing selected
    public IReadOnlyList<VisualLink> LinksTo(string screen) =>
        Document.Behavior is { } graph ? graph.Links.Where(link => link.Target == screen).ToList() : [];

    public string? StartPage => Document.Behavior?.StartPage;

    // A version 1 document has one page, and it is the one the panel starts on.
    public bool IsStart(string screen) => screen == (StartPage ?? Screens[0].Key);

    // ---------- Editing (05-003) ----------

    // Layers are moved and resized in Design only: Logic moves screens and links (PopkaStudio's Map), Try is a run
    // that leaves the document as it was.
    public bool CanEdit => Mode == EditorMode.Design && !Trying && !Blank;
    public bool CanUndo => !Blank && (history.CanUndo || fromBlank);
    public bool CanRedo => Blank ? fromBlank : history.CanRedo;

    public PixelRect RectOf(string key) => Layer(key) is { } layer
        ? layer.Rect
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

    // A group's move is one document edit and one undo step; a rect the document refuses leaves every layer in place.
    public void SetRects(IReadOnlyDictionary<string, PixelRect> rects, string? seriesKey = null)
    {
        RequireEdit();
        if (rects.All(pair => RectOf(pair.Key) == pair.Value)) return;
        Commit(history.Apply(document => document.WithRects(rects), seriesKey));
    }

    // Alt+drag (05-070): the layers stay, their copies land at rects, on this screen or on target. One undo step.
    public void CopyLayers(IReadOnlyDictionary<string, PixelRect> rects, string target)
    {
        RequireEdit();
        // In the order they were chosen, so that the copy of the main layer is the main one
        List<string> keys = [.. Selected.Where(rects.ContainsKey), .. rects.Keys.Where(key => !IsSelected(key))];
        string screen = OwnerOf(keys[0])!.Key;
        var from = LayerGeometry.Bounds(keys.Select(RectOf))!.Value;
        var copies = Document.DuplicateLayers(keys, 0, 0, target);
        var made = copies.Document.WithRects(copies.Keys.Zip(keys).ToDictionary(pair => pair.First, pair => rects[pair.Second]));
        Copied(made, copies.Keys, screen, from);
    }

    private void Copied(Document made, IReadOnlyList<string> copies, string screen, PixelRect from)
    {
        Selected = copies;
        lastCopy = (screen, from, copies);
        Commit(history.Apply(_ => made));
    }

    // A single history entry keeps the screen, local coordinates and identity together.
    public void TransferLayers(IReadOnlyDictionary<string, PixelRect> rects, string target)
    {
        RequireEdit();
        Commit(history.Apply(d => d.MoveLayersToScreen(rects.Keys.ToList(), target).WithRects(rects)));
    }

    public string AddLayer(string kind, PixelRect rect)
    {
        RequireEdit();
        var added = Document.AddLayer(ActiveScreen, kind, rect);
        Selected = [added.Key];
        Commit(history.Apply(_ => added.Document));
        return added.Key;
    }

    public void AddScreen(bool popup)
    {
        RequireEdit();
        var added = WithNewScreen(popup);
        Selected = [];
        ActiveScreen = added.Key;
        Commit(history.Apply(_ => added.Document));
    }

    // ---------- A page or popup deleted, copied, put elsewhere in the list (05-134) ----------

    public bool CanDeleteScreen(string key) => CanCopyScreen(key) && (Screen(key).Kind == ScreenKind.Popup || Screens.Count(screen => screen.Kind == ScreenKind.Page) > 1);
    public bool CanCopyScreen(string key) => CanEdit && !Blank && Screen(key).Kind != ScreenKind.Special;

    // How many links went with it. When it is the screen shown, the next one of its kind is shown, or the one before.
    public int DeleteScreen(string key)
    {
        RequireEdit();
        var deleted = Document.DeleteScreen(key);
        if (ActiveScreen == key)
        {
            var kin = Screens.Where(screen => screen.Kind == Screen(key).Kind).Select(screen => screen.Key).ToList();
            int at = kin.IndexOf(key);
            Selected = [];
            // The last popup leaves the start page
            ActiveScreen = kin.Count == 1 ? deleted.Document.Behavior!.StartPage : kin[at + 1 < kin.Count ? at + 1 : at - 1];
        }
        Commit(history.Apply(_ => deleted.Document));
        return deleted.Links;
    }

    public string DuplicateScreen(string key)
    {
        RequireEdit();
        var added = (Document.Behavior is null ? Document.WithLinks([]) : Document).DuplicateScreen(key);
        Selected = [];
        ActiveScreen = added.Key;
        Commit(history.Apply(_ => added.Document));
        return added.Key;
    }

    // index: among the pages or among the popups
    public void ReorderScreen(string key, int index)
    {
        RequireEdit();
        if (Document.Behavior is null) return;
        var ordered = Document.ReorderScreen(key, index);
        if (!ReferenceEquals(ordered, Document)) Commit(history.Apply(_ => ordered));
    }

    private (Document Document, string Key) WithNewScreen(bool popup)
    {
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        string prefix = popup ? "Popup" : "Page";
        int n = Enumerable.Range(1, int.MaxValue - 1).First(n => !Screens.Any(s => string.Equals(s.Name, $"{prefix} {n}", StringComparison.OrdinalIgnoreCase)));
        var added = popup ? document.AddPopup($"{prefix} {n}") : document.AddPage($"{prefix} {n}");
        return (added.Document, added.Key);
    }

    public void EditProperty(string key, string field, string value, bool screen = false)
    {
        RequireEdit();
        if (!screen && field is "X" or "Y" or "W" or "H")
        {
            double pixels = PixelText.Read(value);
            var rect = RectOf(key);
            SetRect(key, field switch { "X" => rect with { X = pixels }, "Y" => rect with { Y = pixels }, "W" => rect with { Width = pixels }, _ => rect with { Height = pixels } });
            return;
        }
        if (screen && field is CanvasWidth or CanvasHeight)
        {
            int pixels = PixelText.Whole(value);
            Commit(history.Apply(d => d.WithCanvasSize(field == CanvasWidth ? d.Size with { Width = pixels } : d.Size with { Height = pixels })));
            return;
        }
        Commit(history.Apply(d => d.WithProperty(key, field, value, screen)));
    }

    // The canvas's own size in the right card, a field of the project rather than of the page shown
    public const string CanvasWidth = "canvas.width", CanvasHeight = "canvas.height";

    // One value for every selected layer (05-037), one undo step. X, Y, W and H are each layer's own, as Figma sets them
    // for a mixed selection.
    public void EditSelection(string field, string value)
    {
        RequireEdit();
        if (Selected.Count == 0) return;
        if (Selected.Count == 1) { EditProperty(Selection!, field, value); return; }
        if (field is not ("X" or "Y" or "W" or "H")) { Commit(history.Apply(d => d.WithProperties(Selected, field, value))); return; }
        double pixels = PixelText.Read(value);
        SetRects(SelectedLayers.ToDictionary(layer => layer.Key, layer => field switch
        {
            "X" => layer.Rect with { X = pixels }, "Y" => layer.Rect with { Y = pixels },
            "W" => layer.Rect with { Width = pixels }, _ => layer.Rect with { Height = pixels }
        }));
    }

    // Everything selected stretched together, as by a corner of the common frame (05-061)
    public void ScaleSelection(PixelRect frame)
    {
        RequireEdit();
        var scaled = Document.ScaleLayers(Selected, frame);
        if (!ReferenceEquals(scaled, Document)) Commit(history.Apply(_ => scaled));
    }

    // A row, a column or a grid of what is selected (05-058)
    public void TidySelection(TidyShape shape)
    {
        RequireEdit();
        if (!CanTidy(shape)) return;
        var tidy = Document.TidyLayers(Selected, shape);
        if (!ReferenceEquals(tidy, Document)) Commit(history.Apply(_ => tidy));
    }

    // False when the screen is too small for them that way
    public bool CanTidy(TidyShape shape) => CanPlace && Selected.Count > 1 &&
        LayerGeometry.Tidy([.. SelectedLayers.Select(layer => layer.Rect)], shape, Document.Size.Width, Document.Size.Height) is not null;

    // The look of the one selected layer, to give to others, in another project too (05-058)
    public LayerLook? SelectionLook => CanEdit && Selected.Count == 1 ? Document.LookOf(Selected[0]) : null;

    public void GiveLook(LayerLook look)
    {
        RequireEdit();
        if (!CanTake(look)) return;
        var dressed = Document.WithLook(Selected, look);
        if (!ReferenceEquals(dressed, Document)) Commit(history.Apply(_ => dressed));
    }

    public bool CanTake(LayerLook? look) => look is not null && CanEdit && SelectedLayers.Any(layer => look.Fits(layer.Kind, layer.Data["font"] is not null));

    // The width, the height or both of the key object or else the layer chosen first, for all selected (05-037, 05-136)
    public void MatchSelection(LayerAxis? axis)
    {
        RequireEdit();
        if (!CanMatch) return;
        var matched = Document.MatchLayers(Selected, SizeSample!, axis);
        if (!ReferenceEquals(matched, Document)) Commit(history.Apply(_ => matched));
    }

    public bool CanMatch => CanPlace && Selected.Count > 1;

    // Ctrl+D right after a copy goes the same way once more, so a row of buttons is one drag and a few presses (Figma).
    // Otherwise, and where the copies lie on their originals or on another screen, a little aside.
    public void DuplicateSelection()
    {
        RequireEdit();
        if (Selection is null) return;
        if (Marked.Count > 0) { DuplicateMarked(); return; }
        string screen = OwnerOf(Selection)!.Key;
        var now = SelectionBounds!.Value;
        var (dx, dy) = lastCopy is { } last && last.Screen == screen ? (now.X - last.From.X, now.Y - last.From.Y) : (0, 0);
        if ((dx, dy) == (0, 0)) dx = dy = Document.CopyShift;
        var copies = Document.DuplicateLayers(Selected, dx, dy);
        Copied(copies.Document, copies.Keys, screen, now);
    }

    // ---------- Locked and hidden (05-071) ----------

    // One of the selected layers is locked: they are not moved or resized together
    public bool SelectionLocked => Now.Locked;
    public bool SelectionHidden => Selected.Count > 0 && SelectedLayers.All(layer => layer.Hidden);
    private bool CanPlace => CanEdit && !SelectionLocked;

    // One undo step, whatever is selected
    public void Lock(IReadOnlyCollection<string> keys, bool locked) => Set(d => d.LockLayers(keys, locked));
    public void Hide(IReadOnlyCollection<string> keys, bool hidden) => Set(d => d.HideLayers(keys, hidden));

    private void Set(Func<Document, Document> change)
    {
        RequireEdit();
        var changed = change(Document);
        if (!ReferenceEquals(changed, Document)) Commit(history.Apply(_ => changed));
    }

    // The layer list's drag (05-069): the selected layers together, just in front of a layer or just behind it
    public void PlaceSelection(string target, bool above) => Set(d => d.ReorderLayers(Selected, target, above));

    public void DeleteSelection()
    {
        RequireEdit();
        if (Selected.Count == 0) return;
        // What is marked in an even row goes, and the row closes up (05-106)
        if (Marked is { Count: > 0 } some) Commit(history.Apply(d => d.DeleteFromLayout(Selected, some)));
        else Commit(history.Apply(d => d.DeleteLayers(Selected)));
    }

    public void ReorderSelection(bool up)
    {
        RequireEdit();
        if (CanReorder(up)) Commit(history.Apply(d => d.StepLayers(Selected, up)));
    }

    // All the way to the front or the back (05-014)
    public void StackSelection(bool front)
    {
        RequireEdit();
        if (CanReorder(front)) Commit(history.Apply(d => d.StackLayers(Selected, front)));
    }

    // False once the selection already stands together at the front (or the back)
    public bool CanReorder(bool up)
    {
        if (Selection is null || OwnerOf(Selection) is not { } owner) return false;
        if (Selected.Count == owner.Layers.Count) return false;
        return (up ? owner.Layers.TakeLast(Selected.Count) : owner.Layers.Take(Selected.Count)).Any(layer => !IsSelected(layer.Key));
    }

    // Alignment by selection (05-010): one command, one undo step; a selection already in line adds none.
    public void AlignSelection(LayerAlign align, bool toScreen = false)
    {
        RequireEdit();
        if (!CanAlign) return;
        var aligned = Document.AlignLayers(Selected, align, toScreen, KeyObject);
        if (!ReferenceEquals(aligned, Document)) Commit(history.Apply(_ => aligned));
    }

    // With one layer the screen is the frame (Figma), so any selection in Design can be aligned
    public bool CanAlign => CanPlace && Selected.Count > 0;

    // A quarter turn or a mirror image of what is selected, one undo step (05-126)
    public void TurnSelection(LayerTurn turn)
    {
        RequireEdit();
        if (CanTurn(turn)) Commit(history.Apply(d => d.TurnLayers(Selected, turn)));
    }

    // False where it would look the same: a shape by itself has no left and right
    public bool CanTurn(LayerTurn turn)
    {
        if (!CanPlace || Selected.Count == 0) return false;
        var selection = Now;
        var frame = selection.Bounds!.Value;
        return selection.Rects.Any(rect => LayerGeometry.Turn(rect, frame, turn) != rect) ||
            selection.Layers.Any(layer => Document.TurnedFields(layer.ReadData, turn).Any());
    }

    // Equal gaps by selection (05-010): shared out inside the common frame, or a given number of pixels. One undo step.
    public void SpaceSelection(LayerAxis axis, double? gap = null)
    {
        RequireEdit();
        if (gap is null && !CanSpace) return;
        if (EvenGrid is not null)
        {
            if (gap is { } wanted) SpaceSmart(axis, wanted);  // without a number: its gaps are equal already
            return;
        }
        var spaced = Document.SpaceLayers(Selected, axis, gap, KeyObject);
        if (!ReferenceEquals(spaced, Document)) Commit(history.Apply(_ => spaced));
    }

    // Two layers have one gap, so there is something to share out from three on
    public bool CanSpace => CanPlace && Selected.Count > 2;

    // Every gap of the selection by so many pixels (05-057); clicks in a row are one undo step, as the arrow keys'
    public void StepSelectionGaps(LayerAxis axis, int by)
    {
        RequireEdit();
        if (!CanStepGaps(axis, by)) return;
        int most = axis == LayerAxis.Horizontal ? Document.Size.Width : Document.Size.Height;
        var stepped = EvenGrid is { } grid ? Document.SpaceEvenly(Selected, axis, Math.Clamp(grid.GapAfter(0, axis)!.Value + by, 0, most), KeyObject)
            : Document.StepGaps(Selected, axis, by, KeyObject);
        if (!ReferenceEquals(stepped, Document)) Commit(history.Apply(_ => stepped, string.Join('\n', SelectedLayers.Select(layer => layer.Key)) + "gaps" + axis + KeyObject));
    }

    // Closes the gaps there are. Layers that overlap stay as they are: a gap of 0 typed in the field would push them apart.
    public void RemoveSelectionGaps(LayerAxis axis)
    {
        RequireEdit();
        if (!CanStepGaps(axis, -1)) return;
        if (EvenGrid is not null)
        {
            SpaceSmart(axis, 0);
            return;
        }
        var closed = Document.StepGaps(Selected, axis, axis == LayerAxis.Horizontal ? -Document.Size.Width : -Document.Size.Height, KeyObject);
        Commit(history.Apply(_ => closed));
    }

    // Layers that touch or overlap on the axis cannot come closer
    public bool CanStepGaps(LayerAxis axis, int by)
    {
        if (!CanPlace || Selected.Count < 2) return false;
        return by > 0 || (by < 0 && (EvenGrid is { } grid ? grid.GapAfter(0, axis) > 0 : Now.Gaps(axis).Any));
    }

    public double? SelectionGap(LayerAxis axis) => EvenGrid is { } grid ? grid.Gap(axis) : Now.Gaps(axis).Same;

    public void SetStartPage()
    {
        RequireEdit();
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        Commit(history.Apply(_ => document.WithStartPage(ActiveScreen)));
    }

    public void ToggleSpecialScreen()
    {
        RequireEdit();
        var document = Document.Behavior is null ? Document.WithLinks([]) : Document;
        Commit(history.Apply(_ => document.WithSpecialScreen(!Screens.Any(s => s.Kind == ScreenKind.Special))));
    }

    // The arrow keys: 1 px, with Shift 10 px (PopkaStudio main.js); presses in a row are one step.
    public void Nudge(int dx, int dy)
    {
        if (Selected.Count == 0 || (dx == 0 && dy == 0)) return;
        RequireEdit();
        if (SelectionLocked) return;
        var before = Document;
        var next = history.Apply(d => d.MoveLayers(Selected, dx, dy), string.Join('\n', SelectedLayers.Select(layer => layer.Key)) + "nudge");
        // Moving a layer changes only its rect. Its look, visibility, order and selection stay the same.
        if (similar is { } kept && ReferenceEquals(kept.Document, before) && ReferenceEquals(kept.Selection, Selected))
            similar = (next, Selected, kept.Keys);
        // Layers that do not stand evenly do not begin to when all of them move by the same whole pixels
        if (smart is { Value: null } uneven && ReferenceEquals(uneven.Document, before) && ReferenceEquals(uneven.Selection, Selected))
            smart = (next, Selected, null);
        Commit(next, moved: true);
    }

    public bool Undo()
    {
        if (Trying || !CanUndo) return false;
        cutBindings = null;
        if (history.Undo()) { Commit(history.Current); return true; }
        if (!fromBlank) return false;
        (Blank, Mode, Selected) = (true, EditorMode.Design, []);
        Notify();
        return true;
    }

    public bool Redo()
    {
        if (Trying || !CanRedo) return false;
        cutBindings = null;
        if (Blank) Blank = false;
        else history.Redo();
        Commit(history.Current);
        return true;
    }

    private void RequireEdit()
    {
        if (!CanEdit) throw new InvalidOperationException("Layers are moved and resized in Design, not in Logic or Try.");
    }

    // The canvas reads the document again; the selection and the screen stay while their keys exist (an undo of
    // a copy may take the selected layer away).
    // moved: nothing but the places of the selected layers changed, all by the same way
    internal Document BeforeMoves { get; private set; }  // the same object while nothing but places changed

    private void Commit(Document document, bool moved = false)
    {
        if (cutBindings is { } cut)
        {
            var missing = document.Bindings.Where(binding => binding.Missing).Select(binding => binding.Target).ToHashSet(StringComparer.Ordinal);
            if (!cut.Targets.IsSubsetOf(missing)) cutBindings = null;
        }
        var before = moved && picked?.Of(Screens, Selected) == true ? picked : null;
        Screens = Read(document, Screens, geometryOnly: moved);
        if (before is not null) Now.Moved(before);
        if (!moved) BeforeMoves = document;
        if (!Screens.Any(screen => screen.Key == ActiveScreen)) ActiveScreen = document.Behavior?.StartPage ?? Screens[0].Key;
        if (!moved && Selection is not null)
        {
            // The main layer may be gone (an undone copy) or on another screen again (an undone transfer)
            var owner = Selected.Reverse().Select(OwnerOf).FirstOrDefault(screen => screen is not null);
            if (owner is not null) ActiveScreen = owner.Key;
            var keys = Selected.Count > 1 ? owner?.Layers.Select(layer => layer.Key).ToHashSet(StringComparer.Ordinal) : null;
            var left = Selected.Where(key => keys is not null ? keys.Contains(key) : owner?.Layers.Any(layer => layer.Key == key) == true).ToList();
            if (left.Count < Selected.Count) Selected = left;
        }
        Notify();
    }

    // ---------- Try ----------

    public string? TryPage => run?.Page;
    public string? TryPopup => run?.Popup;
    public string? Pressed => run?.Pressed;
    public double SliderValue(string key) => run?.SliderValue(key) ?? TryRun.Untouched;

    // Try starts on the page shown (a popup or the special screen: on the start page), as PopkaStudio runs the screen
    // that Edit has in place. The run has its own state (TryRun); here it only starts, ends and is told of the finger.
    public void StartTry()
    {
        if (Blank) return;
        ShownState = DocumentRules.Roles[0];
        run = new TryRun(Screens, Document.Behavior, Screen(ActiveScreen).Kind == ScreenKind.Page ? ActiveScreen : StartPage ?? Screens[0].Key);
        Notify();
    }

    public void StopTry()
    {
        run = null;
        Notify();
    }

    public void TryPress(double x, double y)
    {
        if (run is null) return;
        run.Press(x, y);
        Notify();
    }

    public void TryMove(double x, double y)
    {
        if (run?.Move(x, y) == true) Notify();
    }

    public void TryRelease()
    {
        run?.Release();
        Notify();
    }

    private void Notify() => Changed?.Invoke();

    // ---------- Reading the document ----------

    // A screen or a layer that is as it was before comes back as the same view (05-019): only what changed is copied, and
    // the canvas keeps the pictures of the other pages. The list itself is always new, a tool sees by it that the document changed.
    private static List<ScreenView> Read(Document document, IReadOnlyList<ScreenView> before, bool geometryOnly = false)
    {
        if (geometryOnly && document.Placement is { } move)
        {
            var screens = before.ToList();
            int index = screens.FindIndex(screen => screen.Key == move.Screen);
            var old = screens[index];
            var rects = move.Rects.Span;
            var changed = new LayerView[old.Layers.Count];
            for (int i = 0; i < changed.Length; i++)
                changed[i] = old.Layers[i] with { X = rects[i].X, Y = rects[i].Y, Source = null, Translated = true };
            screens[index] = old with { Layers = Array.AsReadOnly(changed), Source = null };
            return screens;
        }
        var known = new Lazy<Dictionary<string, LayerView>>(() =>
        {
            var layers = new Dictionary<string, LayerView>(StringComparer.Ordinal);
            foreach (var layer in before.SelectMany(screen => screen.Layers)) layers.TryAdd(layer.Key, layer);
            return layers;
        });
        var parts = document.Parts.ToList();
        if (document.Behavior is null) return [ReadScreen(parts[0].Screen, parts[0].Layers, ScreenKind.Page, before, known, geometryOnly)];
        int pages = document.PageCount;
        // Of all screens the special one alone can be on or off
        return [.. parts.Where(part => part.Screen["enabled"]?.GetValue<bool>() != false).Select((part, i) => ReadScreen(part.Screen, part.Layers,
            part.Screen.ContainsKey("enabled") ? ScreenKind.Special : i < pages ? ScreenKind.Page : ScreenKind.Popup, before, known, geometryOnly))];
    }

    private static ScreenView ReadScreen(JsonObject screen, IReadOnlyList<JsonObject> source, ScreenKind kind, IReadOnlyList<ScreenView> before,
        Lazy<Dictionary<string, LayerView>> known, bool geometryOnly)
    {
        var page = screen["page"]!.AsObject();
        string key = page["key"]!.GetValue<string>();
        var old = before.FirstOrDefault(one => one.Key == key);
        var there = old?.Layers;
        if (old is not null && (old.Kind != kind || !JsonNode.DeepEquals(old.Page, page))) old = null;
        if (old is not null && ReferenceEquals(old.Source, source)) return old;
        var layers = source.Select((layer, i) =>
        {
            // Most layers stand where they stood; the index of the whole project is made only for the others
            var same = i < there?.Count ? there[i] : null;
            if (same is not null && ReferenceEquals(same.Source, layer)) return same;
            string own = layer["key"]!.GetValue<string>();
            if (same?.Key != own) same = known.Value.GetValueOrDefault(own);
            if (same is not null && ReferenceEquals(same.Source, layer)) return same;
            if (same is not null && !geometryOnly && JsonNode.DeepEquals(same.ReadData, layer)) return same with { Source = layer };
            var rect = layer["rect"] is JsonArray { Count: 4 } sides ? Pixels.Read(sides) : default;
            if (same is not null && geometryOnly)
                return same with { X = rect.X, Y = rect.Y, Width = rect.Width, Height = rect.Height, Data = layer, Source = layer, Translated = false, Look = same.Look };
            return new LayerView(own, layer["kind"]?.GetValue<string>() ?? "",
                layer["name"]?.GetValue<string>() ?? "", rect.X, rect.Y, rect.Width, rect.Height, layer) { Source = layer };
        }).ToList();
        return new ScreenView(key, page["name"]?.GetValue<string>() ?? "", kind,
            page["background"]?.GetValue<string>(), layers.AsReadOnly(), page.DeepClone().AsObject()) { Source = source };
    }
}

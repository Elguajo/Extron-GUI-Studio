using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// How a document is kept (05-019): the layers of every screen in lists of their own and all the rest in one small tree,
// the frame. An edit makes anew only the layers, the lists and the frame it changes; the other parts are the very same
// objects in both versions. So 200 undo steps cost what was changed in them, and an undo only goes back to a version.
// It holds as long as nobody changes a part of a finished document: edits go through Draft, which gives them their own copies.
public sealed partial class Document
{
    private readonly JsonObject frame;          // the document as in the file, with no layer in it
    private readonly JsonObject[][] original;     // of each screen in the order of ScreensOf, back to front

    // Repeated full-screen translations share the same immutable source, never a chain of documents.
    // Draft edits, saving and general queries see regular layer nodes, materialized once on demand.
    private readonly Lazy<JsonObject[][]>? translated;
    private JsonObject[][] layers => translated?.Value ?? original;
    private readonly (string Screen, int Index, PixelRect[] Rects)? placement;
    internal (string Screen, ReadOnlyMemory<PixelRect> Rects)? Placement =>
        placement is { } move ? (move.Screen, move.Rects) : null;

    private Document(Document source, int index, string screen, PixelRect[] rects)
        : this(source.frame, source.original, source.Size, source.Behavior)
    {
        Project5 = source.Project5;
        placement = (screen, index, rects);
        translated = new(() =>
        {
            var draft = new Draft(this, original);
            var page = draft.Screens[index];
            for (int i = 0; i < rects.Length; i++)
            {
                Place(page.Edit(i), rects[i]);
            }
            return [.. draft.Screens.Select(s => s.Finish())];
        });
    }

    private static void Place(JsonObject layer, PixelRect position)
    {
        var rect = layer["rect"]!.AsArray();
        rect[0] = Pixels.Node(position.X);
        rect[1] = Pixels.Node(position.Y);
    }

    // What an edit made. The version it began with was checked, so only what is new here is.
    private Document(Draft draft)
    {
        var from = draft.From;
        Project5 = from.Project5;
        frame = draft.Frame;
        original = [.. draft.Screens.Select(screen => screen.Finish())];
        bool framed = !ReferenceEquals(frame, from.frame);
        Size = framed ? SizeOf(frame) : from.Size;
        var added = Added(from).ToList();
        foreach (var layer in added) DocumentRules.CheckFlags(layer);
        if (from.Behavior is null) return;
        var resources = framed ? DocumentRules.CheckFrame(frame) : DocumentRules.Resources(frame);
        bool others = framed && !JsonNode.DeepEquals(frame["resources"], from.frame["resources"]);
        foreach (var layer in others ? layers.SelectMany(list => list) : added) DocumentRules.CheckLayer(layer, resources);
        Behavior = framed || !SameKeys(from) ? new BehaviorGraph(frame, layers) : from.Behavior;
    }

    // Parts that were checked already
    private Document(JsonObject frame, JsonObject[][] layers, CanvasSize size, BehaviorGraph? behavior) =>
        (this.frame, original, Size, Behavior) = (frame, layers, size, behavior);

    private static CanvasSize SizeOf(JsonObject frame) =>
        frame["canvas"] is { } canvas ? DocumentRules.Canvas(canvas) : DocumentRules.Preset(frame["profile"]?.GetValue<string>());

    // Pages, popups and the special screen, if there is one. A document without pages is one screen itself.
    private static List<JsonObject> ScreensOf(JsonObject root) => root.ContainsKey("pages") ? DocumentRules.Screens(root) : [root];

    private static (JsonObject Frame, JsonObject[][] Layers) Split(JsonObject whole)
    {
        var layers = ScreensOf(whole).Select(screen =>
        {
            var list = screen["layers"]!.AsArray();
            var own = list.Select(layer => layer as JsonObject ?? throw new InvalidDataException("Expected layer object.")).ToArray();
            list.Clear();
            return own;
        }).ToArray();
        return (whole, layers);
    }

    // The screens for reading, in the order of the file
    internal IEnumerable<(JsonObject Screen, IReadOnlyList<JsonObject> Layers)> Parts => ScreensOf(frame).Zip(layers, (screen, list) => (screen, (IReadOnlyList<JsonObject>)list));

    internal int PageCount => frame["pages"]!.AsArray().Count;

    // A copy of the whole, the caller's to change
    public JsonObject Snapshot()
    {
        var whole = frame.DeepClone().AsObject();
        int screenIndex = 0;
        foreach (var (screen, list) in ScreensOf(whole).Zip(original))
        {
            var into = screen["layers"]!.AsArray();
            for (int i = 0; i < list.Length; i++)
            {
                var copy = list[i].DeepClone().AsObject();
                if (placement is { } move && move.Index == screenIndex) Place(copy, move.Rects[i]);
                into.Add(copy);
            }
            screenIndex++;
        }
        return whole;
    }

    // Explicit conversion for a copy. Never change the format of the open document.
    public Document AsJilo5()
    {
        if (Project5 is not null) return this;
        // A version 4 vendor may have used the new reserved field for its own format.
        IntegrationBindings.Check(frame);
        return new Document(frame, layers, Size, Behavior) { Project5 = new(new JsonObject(), null) };
    }

    internal JsonObject Envelope()
    {
        var root = new JsonObject { ["schema"] = Schema, ["document"] = Snapshot() };
        if (Project5 is null) return root;
        var project = Jilo5.FromV4(root, Library5);
        var metadata = project["metadata"]!.AsObject();
        foreach (var (key, value) in Project5.Metadata) metadata.Add(key, value?.DeepClone());
        return project;
    }

    // The same envelope as UTF-8, for a step of the history
    internal void WriteTo(Stream stream)
    {
        using var writer = new Utf8JsonWriter(stream);
        Envelope().WriteTo(writer);
    }

    public string Serialize() => Envelope().ToJsonString();

    internal bool SameAs(Document other)
    {
        if (ReferenceEquals(this, other)) return true;
        // Checking the dirty flag against a separately loaded file should not build 1000 layer copies.
        if (placement is { } move && other.placement is null && move.Index < other.original.Length &&
            other.original[move.Index] is { Length: > 0 } list && list[0]["rect"] is JsonArray { Count: 4 } rect &&
            (Pixels.TryRead(rect[0], out var x) && x != move.Rects[0].X || Pixels.TryRead(rect[1], out var y) && y != move.Rects[0].Y))
            return false;
        if (placement is null && other.placement.HasValue) return other.SameAs(this);
        if (ReferenceEquals(original, other.original) && ReferenceEquals(frame, other.frame) &&
            ReferenceEquals(Project5, other.Project5) && (placement.HasValue || other.placement.HasValue))
            return placement is { } a && other.placement is { } b && a.Index == b.Index && a.Rects.AsSpan().SequenceEqual(b.Rects);
        return ((Project5?.SameAs(other.Project5) ?? other.Project5 is null) &&
         (Behavior is null) == (other.Behavior is null) && Same(frame, other.frame) && layers.Length == other.layers.Length &&
            layers.Zip(other.layers).All(two => ReferenceEquals(two.First, two.Second) ||
                (two.First.Length == two.Second.Length && two.First.Zip(two.Second).All(pair => Same(pair.First, pair.Second)))));
    }

    private static bool Same(JsonObject one, JsonObject other) => ReferenceEquals(one, other) || JsonNode.DeepEquals(one, other);

    // The layers the other version does not hold
    private IEnumerable<JsonObject> Added(Document other)
    {
        var lists = other.layers.ToHashSet<JsonObject[]>(ReferenceEqualityComparer.Instance);
        var mine = layers.Where(list => !lists.Contains(list)).ToList();
        if (mine.Count == 0) return [];
        lists.ExceptWith(layers);
        var there = lists.SelectMany(list => list).ToHashSet<JsonObject>(ReferenceEqualityComparer.Instance);
        return mine.SelectMany(list => list).Where(layer => !there.Contains(layer));
    }

    // How much this version holds in memory that the other one does not, in layers (EditHistory). A link or a screen
    // is counted as one, though it takes less.
    internal int Apart(Document other) =>
        ReferenceEquals(original, other.original) && (placement.HasValue || other.placement.HasValue)
            ? placement?.Rects.Length ?? other.placement!.Value.Rects.Length
            : Added(other).Count() + (ReferenceEquals(frame, other.frame) ? 0 : layers.Length + (Behavior?.Links.Count ?? 0));

    // The same elements on the same screens, so the links stand as they stood
    private bool SameKeys(Document other) => layers.Zip(other.layers).All(two => ReferenceEquals(two.First, two.Second) ||
        (two.First.Length == two.Second.Length && two.First.Zip(two.Second).All(pair => ReferenceEquals(pair.First, pair.Second) ||
            (Text(pair.First, "key") == Text(pair.Second, "key") && Text(pair.First, "kind") == Text(pair.Second, "kind")))));

    private static string? Text(JsonObject layer, string field) => layer[field]?.GetValue<string>();

    // A version read back from its packed bytes takes the parts that are the same in a live one, so it costs no more
    // than the others. A part of its own is read again by itself: it would keep the text of the whole document otherwise.
    internal Document Sharing(Document live)
    {
        static JsonObject Alone(JsonObject part) => JsonNode.Parse(part.ToJsonString())!.AsObject();
        var known = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var layer in live.layers.SelectMany(list => list)) known.TryAdd(LayerClip.KeyOf(layer), layer);
        var lists = layers.Select((list, i) =>
        {
            JsonObject[] own = [.. list.Select(layer => known.TryGetValue(LayerClip.KeyOf(layer), out var same) && Same(layer, same) ? same : Alone(layer))];
            return i < live.layers.Length && own.SequenceEqual(live.layers[i]) ? live.layers[i] : own;
        }).ToArray();
        return new Document(Same(frame, live.frame) ? live.frame : Alone(frame), lists, Size, Behavior) { Project5 = Project5 };
    }

    // What an edit works on. Everything it reads belongs to the version it began with; what it changes it asks for by an
    // Edit method, which gives a copy.
    private sealed class Draft
    {
        private JsonObject? own;
        private List<JsonObject> nodes;
        private readonly List<DraftScreen> screens;

        public Draft(Document from, JsonObject[][]? source = null)
        {
            From = from;
            nodes = ScreensOf(from.frame);
            screens = [.. (source ?? from.layers).Select(list => new DraftScreen(this, list))];
        }

        public Document From { get; }
        public JsonObject Frame => own ?? From.frame;
        public IReadOnlyList<DraftScreen> Screens => screens;

        public DraftScreen Screen(string key) => screens.Find(screen => screen.Key == key)
            ?? throw new InvalidOperationException($"Unknown screen '{key}'.");

        public int IndexOf(DraftScreen screen) => screens.IndexOf(screen);
        public JsonObject NodeOf(DraftScreen screen) => nodes[IndexOf(screen)];

        public JsonObject EditFrame()
        {
            if (own is not null) return own;
            own = From.frame.DeepClone().AsObject();
            nodes = ScreensOf(own);
            return own;
        }

        // After the last page or the last popup. The screen comes with an empty list of layers.
        public void AddScreen(JsonObject screen, bool popup)
        {
            var root = EditFrame();
            int pages = root["pages"]!.AsArray().Count, popups = root["popups"]!.AsArray().Count;
            root[popup ? "popups" : "pages"]!.AsArray().Add(screen);
            screens.Insert(popup ? pages + popups : pages, new DraftScreen(this, []));
            nodes = ScreensOf(root);
        }

        // At a place among the pages or among the popups (Document.Screens)
        public void InsertScreen(JsonObject screen, string collection, int index)
        {
            var root = EditFrame();
            root[collection]!.AsArray().Insert(index, screen);
            screens.Insert(First(collection) + index, new DraftScreen(this, []));
            nodes = ScreensOf(root);
        }

        public void RemoveScreen(string collection, int index)
        {
            var root = EditFrame();
            screens.RemoveAt(First(collection) + index);
            root[collection]!.AsArray().RemoveAt(index);
            nodes = ScreensOf(root);
        }

        public void MoveScreen(string collection, int from, int to)
        {
            var root = EditFrame();
            var list = root[collection]!.AsArray();
            var (screen, layers) = (list[from], screens[First(collection) + from]);
            list.RemoveAt(from);
            list.Insert(to, screen);
            screens.Remove(layers);
            screens.Insert(First(collection) + to, layers);
            nodes = ScreensOf(root);
        }

        private int First(string collection) => collection == "pages" ? 0 : Frame["pages"]!.AsArray().Count;

        // The special screen, the last of the screens, comes or, for null, goes
        public void PutSpecial(JsonObject? screen)
        {
            var root = EditFrame();
            if (screen is null) { root.Remove(DocumentRules.Special); screens.RemoveAt(screens.Count - 1); }
            else { root[DocumentRules.Special] = screen; screens.Add(new DraftScreen(this, [])); }
            nodes = ScreensOf(root);
        }
    }

    private sealed class DraftScreen(Draft draft, JsonObject[] shared)
    {
        private List<JsonObject>? own;
        private List<JsonObject> Own => own ??= [.. shared];

        public JsonObject Page => draft.NodeOf(this)["page"]!.AsObject();
        public string Key => Page["key"]!.GetValue<string>();
        public IReadOnlyList<JsonObject> Layers => own is null ? shared : own;

        public JsonObject EditPage()
        {
            draft.EditFrame();
            return Page;
        }

        public JsonObject Edit(int index) => Own[index] = Own[index].DeepClone().AsObject();

        public void Insert(int index, JsonObject layer) => Own.Insert(index, layer);

        public void RemoveAt(int index) => Own.RemoveAt(index);

        // The same layers in another order
        public void Order(IEnumerable<JsonObject> layers) => own = [.. layers];

        public JsonObject[] Finish() => own is null || own.SequenceEqual(shared) ? shared : [.. own];
    }
}

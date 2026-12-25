using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

public sealed record LayerCopy(StudioDocument Document, string Key);
public sealed record LayerCopies(StudioDocument Document, IReadOnlyList<string> Keys);
public sealed record ScreenAdded(StudioDocument Document, string Key);
public sealed record LinkAdded(StudioDocument Document, string Key);

public sealed partial class StudioDocument
{
    // Files of both versions are in use since 20.12.2026: a new top-level field or a new meaning needs the next number
    // and a step that converts the version before it (desktop/CoreTests/Versions).
    private const string Family = "extron-studio/";
    private const string Legacy = "extron-studio/1";
    private const string Interactive = "extron-studio/2";
    // Since 24.12.2026 (05-054): canvas { width, height } stands where version 2 has the profile, the rest is the same.
    // A project with a touch panel is still written as version 2, so the Studios before this one open it.
    private const string Sized = "extron-studio/3";
    private readonly JsonObject data;
    public BehaviorGraph? Behavior { get; }
    public PanelSize Size { get; }
    public string Name => data["name"]!.GetValue<string>();
    // The touch panel; null while the canvas has a size of its own
    public string? Profile => data["profile"]?.GetValue<string>();
    internal string Schema => Behavior is null ? Legacy : Profile is null ? Sized : Interactive;
    public static IReadOnlyDictionary<string, PanelSize> Profiles => StudioRules.Profiles;
    public const int LargestCanvas = StudioRules.LargestCanvas;

    // Every edit builds a new document through here, so a document that breaks the rules never exists.
    private StudioDocument(JsonObject data, bool interactive)
    {
        this.data = data;
        Size = data["canvas"] is { } canvas ? StudioRules.Canvas(canvas) : StudioRules.Profile(data["profile"]?.GetValue<string>());
        foreach (var screen in Screens(data))
            foreach (var layer in screen["layers"] as JsonArray ?? [])
                if (layer is JsonObject one) StudioRules.CheckFlags(one);
        if (!interactive) return;
        StudioRules.Validate(data);
        Behavior = new BehaviorGraph(data);
    }

    // An empty project: one start page, the Offline Page switched off, no popups, resources or links.
    public static StudioDocument Create(string profile, string name)
    {
        if (!StudioRules.Profiles.ContainsKey(profile)) throw new InvalidOperationException($"Unknown panel profile '{profile}'.");
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A project needs a name.");
        return new StudioDocument(Canonical(profile, name, "page-1", Offline("offline", StudioRules.OfflineObjectId),
            new JsonArray(Screen("page-1", "Page 1", 1)), new JsonArray(), new JsonArray(), new JsonArray()), true);
    }

    // The same on a canvas of any size, as a frame drawn in Figma: the touch panel is chosen later or never
    public static StudioDocument Create(PanelSize size, string name)
    {
        var data = Create(StudioRules.Profiles.Keys.First(), name).Snapshot();
        data.Remove("profile");
        data.Insert(0, "canvas", Canvas(size));
        return new StudioDocument(data, true);
    }

    private static JsonObject Canvas(PanelSize size) => new() { ["width"] = size.Width, ["height"] = size.Height };

    public static StudioDocument Read(string json)
    {
        var root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false })
            as JsonObject ?? throw new InvalidDataException("Expected a JSON object.");
        bool interactive = false, sized = false;
        if (root.ContainsKey("schema"))
        {
            string? schema = root["schema"]?.GetValue<string>();
            if (schema is not null && schema.StartsWith(Family, StringComparison.Ordinal) &&
                int.TryParse(schema.AsSpan(Family.Length), System.Globalization.NumberStyles.None, null, out int version) && version > 3)
                throw new InvalidDataException($"This project was saved by a newer version of Studio ({schema}). Update Studio to open it; the file was not changed.");
            if (schema is not (Legacy or Interactive or Sized) || root.Count != 2)
                throw new InvalidDataException("Unsupported Studio document version or envelope.");
            sized = schema == Sized;
            interactive = sized || schema == Interactive;
            root = root["document"] as JsonObject ?? throw new InvalidDataException("Missing document.");
        }
        string[] fields = interactive
            ? [sized ? "canvas" : "profile", "name", "startPage", "offline", "pages", "popups", "resources", "links"]
            : ["profile", "name", "page", "layers"];
        if (root.Count != fields.Length || !fields.All(root.ContainsKey) ||
            (!interactive && (root["page"] is not JsonObject || root["layers"] is not JsonArray)) ||
            string.IsNullOrWhiteSpace(root["name"]?.GetValue<string>()) ||
            (!sized && string.IsNullOrWhiteSpace(root["profile"]?.GetValue<string>())))
            throw new InvalidDataException("Invalid Studio document fields.");
        return new StudioDocument(root, interactive);
    }

    public JsonObject Snapshot() => data.DeepClone().AsObject();

    internal bool SameAs(StudioDocument other) => ReferenceEquals(this, other) ||
        ((Behavior is null) == (other.Behavior is null) && JsonNode.DeepEquals(data, other.data));

    public StudioDocument WithLinks(IEnumerable<VisualLink> links)
    {
        var updated = Snapshot();
        if (Behavior is null)
        {
            var (keys, objects, _) = Identities(Screens(updated));
            string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => n == 1 ? "offline" : $"offline-{n}").First(k => !keys.Contains(k));
            int id = Enumerable.Range(1, StudioRules.OfflineObjectId).Select(n => StudioRules.OfflineObjectId + 1 - n).First(n => !objects.Contains(n));
            var screen = new JsonObject { ["page"] = updated["page"]!.DeepClone(), ["layers"] = updated["layers"]!.DeepClone() };
            updated = Canonical(updated["profile"]!.GetValue<string>(), updated["name"]!.GetValue<string>(),
                screen["page"]!["key"]!.GetValue<string>(), Offline(key, id), new JsonArray(screen), new JsonArray(),
                new JsonArray(), new JsonArray());
        }
        updated["links"] = BehaviorGraph.Encode(links);
        return new StudioDocument(updated, true);
    }

    // A new page goes last with the next free key page-N and the next free Object ID after the last page.
    public ScreenAdded AddPage(string name) => AddScreen(name, false);

    public ScreenAdded AddPopup(string name) => AddScreen(name, true);

    private ScreenAdded AddScreen(string name, bool popup)
    {
        var updated = EditableCopy(popup ? nameof(AddPopup) : nameof(AddPage));
        var screens = Screens(updated);
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A page needs a name.");
        if (screens.Any(screen => string.Equals(screen["page"]?["name"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Screen name '{name}' is already used.");
        var (keys, objects, _) = Identities(screens);
        ReserveLinkEnds(keys);
        string prefix = popup ? "popup" : "page";
        string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"{prefix}-{n}").First(k => !keys.Contains(k));
        var pages = updated["pages"]!.AsArray();
        int id = Allocate(objects, pages[^1]!["page"]!["objectId"], "Object ID");
        updated[popup ? "popups" : "pages"]!.AsArray().Add(Screen(key, name, id));
        return new(new StudioDocument(updated, true), key);
    }

    // Only a page can start the panel: not a popup and not the Offline Page.
    public StudioDocument WithStartPage(string key)
    {
        var updated = EditableCopy(nameof(WithStartPage));
        if (!updated["pages"]!.AsArray().Any(screen => screen?["page"]?["key"]?.GetValue<string>() == key))
            throw new InvalidOperationException($"'{key}' is not a page.");
        updated["startPage"] = key;
        return new StudioDocument(updated, true);
    }

    // A canvas of its own size becomes a touch panel's. Rects stay: what no longer fits is the check's to say.
    public StudioDocument WithPanel(string profile)
    {
        var updated = EditableCopy(nameof(WithPanel));
        if (!StudioRules.Profiles.ContainsKey(profile)) throw new InvalidOperationException($"Unknown panel profile '{profile}'.");
        if (Profile is not null) throw new InvalidOperationException("The project has its touch panel already.");
        updated.Remove("canvas");
        updated.Insert(0, "profile", profile);
        return new StudioDocument(updated, true);
    }

    public StudioDocument WithCanvasSize(PanelSize size)
    {
        var updated = EditableCopy(nameof(WithCanvasSize));
        if (Profile is not null) throw new InvalidOperationException("The touch panel sets the size of this canvas.");
        updated["canvas"] = Canvas(size);
        return new StudioDocument(updated, true);
    }

    public StudioDocument WithName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A project needs a name.");
        var updated = Snapshot();
        updated["name"] = name;
        return new StudioDocument(updated, Behavior is not null);
    }

    // GDL enableOfflineField: the panel shows the Offline Page when it loses the controller.
    public StudioDocument WithOfflinePage(bool enabled)
    {
        var updated = EditableCopy(nameof(WithOfflinePage));
        updated["offline"]!["enabled"] = enabled;
        return new StudioDocument(updated, true);
    }

    private JsonObject EditableCopy(string operation) => Behavior is not null
        ? Snapshot()
        : throw new InvalidOperationException($"{operation} needs a Studio/2 document.");

    private static JsonObject Canonical(string profile, string name, string startPage, JsonObject offline,
        JsonArray pages, JsonArray popups, JsonArray resources, JsonArray links) => new()
    {
        ["profile"] = profile, ["name"] = name, ["startPage"] = startPage, ["offline"] = offline,
        ["pages"] = pages, ["popups"] = popups, ["resources"] = resources, ["links"] = links
    };

    private static JsonObject Screen(string key, string name, int objectId) => new()
    {
        ["page"] = new JsonObject { ["key"] = key, ["name"] = name, ["objectId"] = objectId },
        ["layers"] = new JsonArray()
    };

    private static JsonObject Offline(string key, int objectId)
    {
        var screen = Screen(key, StudioRules.OfflineName, objectId);
        return new JsonObject { ["enabled"] = false, ["page"] = screen["page"]!.DeepClone(), ["layers"] = new JsonArray() };
    }

    // A link that lost its end keeps the key for repair, so a new page or copy must not take that key over:
    // the link would silently start working with another element.
    private void ReserveLinkEnds(HashSet<string> keys)
    {
        foreach (var link in Behavior?.Links ?? [])
        {
            keys.Add(link.Source);
            keys.Add(link.Target);
        }
    }

    private static (HashSet<string> Keys, HashSet<int> Objects, HashSet<int> Controls) Identities(List<JsonObject> screens)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var objects = new HashSet<int>();
        var controls = new HashSet<int>();
        foreach (var node in screens.SelectMany(screen => new[] { screen["page"] }.Concat(screen["layers"]!.AsArray())))
        {
            if (node?["key"]?.GetValue<string>() is { } id) keys.Add(id);
            if (node?["objectId"] is JsonValue objectId) objects.Add(objectId.GetValue<int>());
            if (node?["controlId"] is JsonValue controlId) controls.Add(controlId.GetValue<int>());
        }
        return (keys, objects, controls);
    }

    public const int CopyShift = 12;

    // Like PopkaStudio's duplicate: the copy follows the original, shifted by 12 px, named "... copy".
    // Unlike PopkaStudio, links stay keyed to the original, so the copy runs no actions until linked.
    public LayerCopy DuplicateLayer(string key)
    {
        var copy = DuplicateLayers([key]);
        return new(copy.Document, copy.Keys[0]);
    }

    // The copies of a group keep its stacking order and lie together right above its front layer, so no original
    // covers a copy. One layer's copy lands right after it, as before. Keys come back in the order asked for.
    // dx, dy: how far the copies stand from their originals (05-070).
    public LayerCopies DuplicateLayers(IReadOnlyCollection<string> layerKeys, int dx = CopyShift, int dy = CopyShift)
    {
        var updated = Snapshot();
        var screens = Screens(updated);
        var (owner, indexes) = FindGroup(screens, layerKeys);
        var (keys, objects, controls) = Identities(screens);
        ReserveLinkEnds(keys);

        var copies = new Dictionary<string, string>(StringComparer.Ordinal);
        var made = new List<JsonObject>();
        var groups = GroupKeys(screens);
        int place = indexes[^1] + 1;
        foreach (var original in indexes.Select(index => owner[index]!.AsObject()).ToList())
        {
            string key = original["key"]!.GetValue<string>();
            var copy = original.DeepClone().AsObject();
            string copyKey = Enumerable.Range(2, int.MaxValue - 2).Select(n => $"{key}-{n}").First(k => !keys.Contains(k));
            keys.Add(copyKey);
            copy["key"] = copyKey;
            copy["name"] = $"{copy["name"]?.GetValue<string>()} copy";
            int objectId = Allocate(objects, copy["objectId"], "Object ID");
            objects.Add(objectId);
            copy["objectId"] = objectId;
            copy.Remove(StudioRules.Locked);  // a copy is made to be put somewhere
            if (copy["controlId"] is not null)
            {
                int controlId = Allocate(controls, copy["controlId"], "Control ID");
                controls.Add(controlId);
                copy["controlId"] = controlId;
            }
            if (copy["rect"] is JsonArray { Count: 4 } rect)
            {
                rect[0] = checked(rect[0]!.GetValue<int>() + dx);
                rect[1] = checked(rect[1]!.GetValue<int>() + dy);
            }
            owner.Insert(place++, copy);
            made.Add(copy);
            copies[key] = copyKey;
        }
        Regroup(made, groups);
        return new(new StudioDocument(updated, Behavior is not null), layerKeys.Select(key => copies[key]).ToList());
    }

    // Like PopkaStudio's remove(id): the layer goes together with its arrows, because an arrow belongs to its
    // source. Links into a screen are not touched. Undo restores both from the history by key.
    public StudioDocument DeleteLayer(string key) => DeleteLayers([key]);

    public StudioDocument DeleteLayers(IReadOnlyCollection<string> layerKeys)
    {
        var updated = Snapshot();
        var (owner, indexes) = FindGroup(Screens(updated), layerKeys);
        foreach (int index in indexes.Reverse()) owner.RemoveAt(index);
        var gone = layerKeys.ToHashSet(StringComparer.Ordinal);
        if (updated["links"] is JsonArray links)
            foreach (var link in links.Where(link => link?["source"]?.GetValue<string>() is { } source && gone.Contains(source)).ToList())
                links.Remove(link);
        return new StudioDocument(updated, Behavior is not null);
    }

    // Like PopkaStudio's moveLayer: one command shifts the layer; keys, IDs and links stay as they are.
    // The core does not know the profile size, so bounds are left to export validation.
    public StudioDocument MoveLayer(string key, int dx, int dy) => MoveLayers([key], dx, dy);

    // The layers of one screen shift together or not at all.
    public StudioDocument MoveLayers(IReadOnlyCollection<string> layerKeys, int dx, int dy)
    {
        var updated = Snapshot();
        var (owner, indexes) = FindGroup(Screens(updated), layerKeys);
        foreach (int index in indexes)
        {
            if (owner[index]!["rect"] is not JsonArray { Count: 4 } rect)
                throw new InvalidDataException($"Layer '{owner[index]!["key"]}' has no rect.");
            if ((dx, dy) != (0, 0)) RequireUnlocked(owner[index]!);
            rect[0] = checked(rect[0]!.GetValue<int>() + dx);
            rect[1] = checked(rect[1]!.GetValue<int>() + dy);
        }
        return new StudioDocument(updated, Behavior is not null);
    }

    // The canvas's drag and resize (05-003): the whole rect at once, in whole panel pixels as GDL keeps them.
    // A control is at least 1 × 1; bounds against the profile are left to export validation, as for MoveLayer.
    public StudioDocument WithRect(string key, PixelRect rect) =>
        WithRects(new Dictionary<string, PixelRect> { [key] = rect });

    // A group moves as one edit: every rect is checked before a document comes back, so one bad rect rejects all.
    public StudioDocument WithRects(IReadOnlyDictionary<string, PixelRect> rects)
    {
        foreach (var (key, rect) in rects)
            if (rect.Width < 1 || rect.Height < 1)
                throw new InvalidOperationException($"Layer '{key}' needs a size of at least 1 × 1, not {rect.Width} × {rect.Height}.");
        var updated = Snapshot();
        var (owner, indexes) = FindGroup(Screens(updated), rects.Keys.ToList());
        foreach (int index in indexes)
        {
            string key = owner[index]!["key"]!.GetValue<string>();
            if (owner[index]!["rect"] is not JsonArray { Count: 4 } before)
                throw new InvalidDataException($"Layer '{key}' has no rect.");
            var rect = rects[key];
            if (!before.Select(side => side!.GetValue<int>()).SequenceEqual([rect.X, rect.Y, rect.Width, rect.Height])) RequireUnlocked(owner[index]!);
            owner[index]!["rect"] = new JsonArray(rect.X, rect.Y, rect.Width, rect.Height);
        }
        return new StudioDocument(updated, Behavior is not null);
    }

    // Like PopkaStudio's move(id, targetId, above): only within one screen; the front layer is the last one,
    // so "above" puts the layer right after the target and "below" right before it.
    public StudioDocument ReorderLayer(string key, string targetKey, bool above) => ReorderLayers([key], targetKey, above);

    // The layer list's drag (05-069): the group gathers next to the target and keeps its own order. Layers already
    // there come back as this document, so the editor adds no undo step.
    public StudioDocument ReorderLayers(IReadOnlyCollection<string> layerKeys, string targetKey, bool above)
    {
        if (layerKeys.Contains(targetKey)) throw new InvalidOperationException($"Layer '{targetKey}' cannot be placed relative to itself.");
        var updated = Snapshot();
        var screens = Screens(updated);
        var (owner, indexes) = FindGroup(screens, layerKeys);
        var (home, at) = FindLayer(screens, targetKey);
        if (home != owner) throw new InvalidOperationException($"Layer '{targetKey}' is on another screen.");
        var layers = owner.ToList();
        var target = layers[at];
        var group = indexes.Select(index => layers[index]).ToList();
        var placed = layers.Except(group).ToList();
        placed.InsertRange(placed.IndexOf(target) + (above ? 1 : 0), group);
        if (placed.SequenceEqual(layers)) return this;
        owner.Clear();
        foreach (var layer in placed) owner.Add(layer);
        return new StudioDocument(updated, Behavior is not null);
    }

    // Like GUI Designer's Cut → Paste (keep IDs the same) between a page and a popup: Control ID, name and rect stay.
    // The key and Object ID stay too, so links follow the layer. IDs are already unique in the document, so no
    // conflict can arise. index is the layer's final place in the target screen.
    public StudioDocument MoveLayerToScreen(string key, string screenKey, int index)
    {
        var updated = Snapshot();
        var screens = Screens(updated);
        var (owner, from) = FindLayer(screens, key);
        var target = screens.FirstOrDefault(screen => screen["page"]?["key"]?.GetValue<string>() == screenKey)
            ?? throw new InvalidOperationException($"Unknown screen '{screenKey}'.");
        var layers = target["layers"]!.AsArray();
        int count = layers.Count - (layers == owner ? 1 : 0);
        if (index < 0 || index > count)
            throw new InvalidOperationException($"Index {index} is outside 0–{count} in screen '{screenKey}'.");
        var layer = owner[from]!;
        if (layers != owner) RequireUnlocked(layer);
        owner.RemoveAt(from);
        layers.Insert(index, layer);
        return new StudioDocument(updated, Behavior is not null);
    }

    // The group goes to the front of the target screen and keeps its own stacking order; identity stays as above.
    public StudioDocument MoveLayersToScreen(IReadOnlyCollection<string> layerKeys, string screenKey)
    {
        var updated = Snapshot();
        var screens = Screens(updated);
        var (owner, indexes) = FindGroup(screens, layerKeys);
        var target = screens.FirstOrDefault(screen => screen["page"]?["key"]?.GetValue<string>() == screenKey)
            ?? throw new InvalidOperationException($"Unknown screen '{screenKey}'.");
        var moving = indexes.Select(index => owner[index]!).ToList();
        if (target["layers"] != owner) moving.ForEach(RequireUnlocked);
        foreach (var layer in moving) owner.Remove(layer);
        foreach (var layer in moving) target["layers"]!.AsArray().Add(layer);
        return new StudioDocument(updated, Behavior is not null);
    }

    // One step forward or backward: each layer passes its neighbour unless that one belongs to the group too,
    // so the group keeps its own order and stops together at the front or the back.
    public StudioDocument StepLayers(IReadOnlyCollection<string> layerKeys, bool forward)
    {
        var updated = Snapshot();
        var (owner, indexes) = FindGroup(Screens(updated), layerKeys);
        var layers = owner.ToList();
        var group = indexes.Select(index => layers[index]).ToHashSet();
        int step = forward ? 1 : -1;
        foreach (int index in forward ? indexes.Reverse() : indexes)
        {
            int next = index + step;
            if (next < 0 || next >= layers.Count || group.Contains(layers[next])) continue;
            (layers[index], layers[next]) = (layers[next], layers[index]);
        }
        owner.Clear();
        foreach (var layer in layers) owner.Add(layer);
        return new StudioDocument(updated, Behavior is not null);
    }

    // Illustrator's Bring to Front and Send to Back (05-014): the selected layers go to one end of their screen's stack
    // and keep their own order. Layers already there come back as this document, so the editor adds no undo step.
    public StudioDocument StackLayers(IReadOnlyCollection<string> layerKeys, bool front)
    {
        var updated = Snapshot();
        var (owner, indexes) = FindGroup(Screens(updated), layerKeys);
        var layers = owner.ToList();
        var group = indexes.Select(index => layers[index]).ToHashSet();
        var stacked = layers.OrderBy(layer => group.Contains(layer) == front).ToList();    // OrderBy is stable
        if (stacked.SequenceEqual(layers)) return this;
        owner.Clear();
        foreach (var layer in stacked) owner.Add(layer);
        return new StudioDocument(updated, Behavior is not null);
    }

    // Figma's alignment by selection (05-010): two or more layers of one screen line up inside their common frame;
    // a single layer lines up with its screen, as Figma aligns one layer to its parent frame. No key object yet (its
    // gesture is open, docs/reference/DESIGN_TOOLS.ru.md). Size, keys, IDs and links stay. A group already in line
    // comes back as this document, so the editor adds no undo step.
    // toScreen: the layers go to the screen's edge or centre as one group and keep their places to each other, as GUI
    // Designer's Align Page and Figma's Shift+click (05-057; until then each layer went there by itself)
    public StudioDocument AlignLayers(IReadOnlyCollection<string> layerKeys, LayerAlign align, bool toScreen = false)
    {
        var rects = GroupRects(layerKeys);
        var frame = toScreen || rects.Count == 1 ? new PixelRect(0, 0, Size.Width, Size.Height) : LayerGeometry.Bounds(rects.Values)!.Value;
        if (!toScreen) return Placed(rects, rects.Values.Select(rect => LayerGeometry.Align(rect, frame, align)));
        var group = LayerGeometry.Bounds(rects.Values)!.Value;
        var there = LayerGeometry.Align(group, frame, align);
        return Placed(rects, rects.Values.Select(rect => rect with { X = rect.X + there.X - group.X, Y = rect.Y + there.Y - group.Y }));
    }

    // Equal gaps along one axis (05-010). Without a gap the outer layers hold the common frame and the ones between
    // them move, so it takes three; with a gap the first layer stays, as no key object can be chosen yet.
    public StudioDocument SpaceLayers(IReadOnlyCollection<string> layerKeys, LayerAxis axis, int? gap = null)
    {
        var rects = GroupRects(layerKeys);
        int least = gap is null ? 3 : 2, most = axis == LayerAxis.Horizontal ? Size.Width : Size.Height;
        if (rects.Count < least) throw new InvalidOperationException($"Equal spacing needs at least {least} layers.");
        if (gap < 0 || gap > most) throw new InvalidOperationException($"The gap must be a whole number of pixels from 0 to {most}.");
        return Placed(rects, LayerGeometry.Space([.. rects.Values], axis, gap));
    }

    // GUI Designer's Increase and Decrease (05-057): every gap by so many pixels, the first layer stays
    public StudioDocument StepGaps(IReadOnlyCollection<string> layerKeys, LayerAxis axis, int by)
    {
        var rects = GroupRects(layerKeys);
        int most = axis == LayerAxis.Horizontal ? Size.Width : Size.Height;
        if (rects.Count < 2) throw new InvalidOperationException("A gap needs at least 2 layers.");
        if (by < -most || by > most) throw new InvalidOperationException($"The step must be a whole number of pixels from -{most} to {most}.");
        return Placed(rects, LayerGeometry.StepGaps([.. rects.Values], axis, by));
    }

    // A row, a column or a grid of scattered layers (05-058)
    public StudioDocument TidyLayers(IReadOnlyCollection<string> layerKeys, TidyShape shape)
    {
        var rects = GroupRects(layerKeys);
        if (rects.Count < 2) throw new InvalidOperationException("There is nothing to tidy in fewer than 2 layers.");
        return Placed(rects, LayerGeometry.Tidy([.. rects.Values], shape, Size.Width, Size.Height)
            ?? throw new InvalidOperationException("The layers do not fit the screen that way."));
    }

    // The layers stretched together into a new common frame (05-061)
    public StudioDocument ScaleLayers(IReadOnlyCollection<string> layerKeys, PixelRect frame)
    {
        var rects = GroupRects(layerKeys);
        if (rects.Count < 2) throw new InvalidOperationException("Stretching together needs at least 2 layers.");
        if (frame.Width < 1 || frame.Height < 1) throw new InvalidOperationException($"The frame needs a size of at least 1 × 1, not {frame.Width} × {frame.Height}.");
        return Placed(rects, LayerGeometry.Scale([.. rects.Values], frame));
    }

    // The width, the height or both (no axis) of one of the layers for all of them (05-037, GUI Designer's Layout →
    // Sizing); their top left corners stay
    public StudioDocument MatchLayers(IReadOnlyCollection<string> layerKeys, string like, LayerAxis? axis)
    {
        var rects = GroupRects(layerKeys);
        if (rects.Count < 2) throw new InvalidOperationException("The same size needs at least 2 layers.");
        if (!rects.TryGetValue(like, out var model)) throw new InvalidOperationException($"Layer '{like}' is not one of the layers given.");
        return Placed(rects, rects.Values.Select(rect => rect with
        {
            Width = axis == LayerAxis.Vertical ? rect.Width : model.Width, Height = axis == LayerAxis.Horizontal ? rect.Height : model.Height
        }));
    }

    // The group's rects in document order
    private OrderedDictionary<string, PixelRect> GroupRects(IReadOnlyCollection<string> layerKeys)
    {
        var (owner, indexes) = FindGroup(Screens(data), layerKeys);
        var rects = new OrderedDictionary<string, PixelRect>();
        foreach (int index in indexes)
        {
            string key = owner[index]!["key"]!.GetValue<string>();
            if (owner[index]!["rect"] is not JsonArray { Count: 4 } rect)
                throw new InvalidDataException($"Layer '{key}' has no rect.");
            rects[key] = new(rect[0]!.GetValue<int>(), rect[1]!.GetValue<int>(), rect[2]!.GetValue<int>(), rect[3]!.GetValue<int>());
        }
        return rects;
    }

    // A group that already stands there comes back as this document
    private StudioDocument Placed(OrderedDictionary<string, PixelRect> rects, IEnumerable<PixelRect> places)
    {
        var placed = rects.Keys.Zip(places).ToDictionary(pair => pair.First, pair => pair.Second);
        return placed.All(pair => rects[pair.Key] == pair.Value) ? this : WithRects(placed);
    }

    private List<JsonObject> Screens(JsonObject root) => root.ContainsKey("pages") ? StudioRules.Screens(root) : [root];

    // Page keys are not layers: only layer lists are searched.
    private static (JsonArray Layers, int Index) FindLayer(List<JsonObject> screens, string key)
    {
        foreach (var screen in screens)
        {
            var layers = screen["layers"]!.AsArray();
            for (int i = 0; i < layers.Count; i++)
                if (layers[i]?["key"]?.GetValue<string>() == key) return (layers, i);
        }
        throw new InvalidOperationException($"Unknown layer '{key}'.");
    }

    // A group lives on one screen. The indexes come back in stacking order, whatever order the keys are in.
    private static (JsonArray Layers, IReadOnlyList<int> Indexes) FindGroup(List<JsonObject> screens, IReadOnlyCollection<string> keys)
    {
        if (keys.Count == 0) throw new InvalidOperationException("No layers are given.");
        var (owner, _) = FindLayer(screens, keys.First());
        var wanted = keys.ToHashSet(StringComparer.Ordinal);
        var indexes = new List<int>();
        for (int i = 0; i < owner.Count; i++)
            if (owner[i]?["key"]?.GetValue<string>() is { } key && wanted.Contains(key)) indexes.Add(i);
        if (indexes.Count == wanted.Count) return (owner, indexes);
        foreach (var key in wanted)
            if (FindLayer(screens, key).Layers != owner) throw new InvalidOperationException($"Layer '{key}' is on another screen.");
        throw new InvalidDataException("Layer keys are not unique.");
    }

    // EXUI/5 addresses IDs 1–65535. Search upward from the original, then wrap, so copies stay near it.
    private static int Allocate(HashSet<int> used, JsonNode? original, string field)
    {
        const int Max = 65535;
        int start = original?.GetValue<int>() ?? throw new InvalidDataException($"Layer has no {field}.");
        for (int step = 1; step < Max; step++)
        {
            int id = (start - 1 + step) % Max + 1;
            if (!used.Contains(id)) return id;
        }
        throw new InvalidOperationException($"No free {field} in 1–{Max}.");
    }

    // The same envelope as Serialize, written straight into a stream without copying the document (EditHistory).
    internal void WriteTo(Stream stream)
    {
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteString("schema", Schema);
        writer.WritePropertyName("document");
        data.WriteTo(writer);
        writer.WriteEndObject();
    }

    public string Serialize() => new JsonObject
    {
        ["schema"] = Schema,
        ["document"] = Snapshot()
    }.ToJsonString();
}

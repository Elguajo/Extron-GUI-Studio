using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

public sealed record LayerCopy(Document Document, string Key);
public sealed record LayerCopies(Document Document, IReadOnlyList<string> Keys);
public sealed record ScreenAdded(Document Document, string Key);
public sealed record LinkAdded(Document Document, string Key);

public sealed partial class Document
{
    // Files of every version are in use: a new top-level field or a new meaning needs the next number and a step that
    // converts the versions before it (desktop/CoreTests/Versions). Version 1 is one screen, 2 has pages and links, 3 a
    // canvas of its own size in place of a preset. Version 4 (docs/schema-4.ru.md) is all of them: the special
    // screen is there once it is needed, and a device maker's numbers stand in "integrations", not on every layer.
    private const string Family = "jilo/";
    private const int Latest = 4;
    internal const string Schema = "jilo/4";
    // New projects still use schema 4. A schema 5 document keeps its envelope through edits and history.
    private sealed record ProjectData(JsonObject Metadata, ComponentLibrary? Library)
    {
        public bool SameAs(ProjectData? other) => ReferenceEquals(this, other) ||
            (other is not null && JsonNode.DeepEquals(Metadata, other.Metadata) &&
             (ReferenceEquals(Library, other.Library) || Library?.SameAs(other.Library) == true));
    }
    private ProjectData? Project5 { get; init; }
    private ComponentLibrary? Library5 => Project5?.Library;
    // Read from a file of an earlier version, which the next save turns into this one
    internal bool Converted { get; private init; }
    public BehaviorGraph? Behavior { get; }
    public CanvasSize Size { get; }
    public string Name => frame["name"]!.GetValue<string>();
    // The touch panel; null while the canvas has a size of its own. It may be one this program does not offer.
    public string? Preset => (frame["profile"] ?? frame["canvas"]?["preset"])?.GetValue<string>();
    public static IReadOnlyDictionary<string, CanvasSize> Presets => ProjectSetup.Current.Presets;
    // A key an edition may give a preset of its own
    public static bool IsOwnPreset(string? key) => DocumentRules.IsKey(key) && !DocumentRules.Presets.ContainsKey(key!);
    public const int LargestCanvas = DocumentRules.LargestCanvas;

    // A whole document from a file or built anew: every rule is checked. The tree becomes this document's.
    private Document(JsonObject data, bool interactive)
    {
        Size = SizeOf(data);
        Integrations.Check(data);
        foreach (var screen in ScreensOf(data)) DocumentRules.CheckPage(screen["page"]);
        foreach (var screen in ScreensOf(data))
            foreach (var layer in screen["layers"] as JsonArray ?? [])
                if (layer is JsonObject one) DocumentRules.CheckFlags(one);
        if (interactive)
        {
            DocumentRules.Validate(data);
            Behavior = new BehaviorGraph(data);
        }
        (frame, original) = Split(data);
    }

    // An empty project: one start page, no special screen, popups, resources or links.
    public static Document Create(string preset, string name)
    {
        if (!Presets.TryGetValue(preset, out var size)) throw new InvalidOperationException($"Unknown canvas preset '{preset}'.");
        return Create(Canvas(preset, size), name);
    }

    // The same on a canvas of any size, as a frame drawn in Figma: the touch panel is chosen later or never
    public static Document Create(CanvasSize size, string name) => Create(Canvas(size), name);

    private static Document Create((string Field, JsonNode Value) canvas, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A project needs a name.");
        return new Document(Canonical(canvas, name, "page-1", new JsonArray(Screen("page-1", "Page 1")), new JsonArray()), true).SetUp();
    }

    // The field that sets the size. A general preset is its key alone, every program knows its size.
    private static (string Field, JsonNode Value) Canvas(string preset, CanvasSize size)
    {
        if (DocumentRules.Presets.ContainsKey(preset)) return ("profile", preset);
        var canvas = Canvas(size);
        canvas.Value["preset"] = preset;
        return canvas;
    }

    private static (string Field, JsonNode Value) Canvas(CanvasSize size) => ("canvas", new JsonObject { ["width"] = size.Width, ["height"] = size.Height });

    private static (string Field, JsonNode Value) CanvasOf(JsonObject data) => data["canvas"] is { } canvas ? ("canvas", canvas.DeepClone()) : ("profile", data["profile"]!.DeepClone());

    // The numbers this program gives, for the elements that have none yet: of a program without them, or of a kind that
    // got them later. They depend on the project alone, so until it is saved every opening gives the same ones.
    private Document SetUp()
    {
        var draft = new Draft(this);
        if (!Elements(draft.Screens).Any(Integrations.Lacks)) return this;
        var numbers = NumbersOf(draft.Screens);
        foreach (var screen in draft.Screens)
        {
            if (Integrations.Lacks(screen.Page)) numbers.Make(screen.EditPage());
            for (int i = 0; i < screen.Layers.Count; i++)
                if (Integrations.Lacks(screen.Layers[i])) numbers.Make(screen.Edit(i));
        }
        return new Document(draft) { Converted = Converted };
    }

    private static readonly JsonDocumentOptions Strict = new() { AllowDuplicateProperties = false };

    public static Document Read(string json) => Read(JsonNode.Parse(json, documentOptions: Strict));

    // UTF-8, without a string of the whole document on the way (EditHistory)
    internal static Document Read(Stream json) => Read(JsonNode.Parse(json, documentOptions: Strict));

    // The project.json of a package. Inside one there is version 5 alone, as the owner decided on 31.12.2026: earlier
    // versions were never packed, and another maker's structure is not guessed at.
    internal static Document ReadPackage(JsonObject project)
    {
        string? schema = (project["schema"] ?? project["format"]) is JsonValue tag && tag.TryGetValue<string>(out var id) ? id : null;
        if (!project.ContainsKey("schema") || schema != Jilo5.Schema)
            throw new ProjectPackageException($"it holds {schema ?? "a project without a version"}, this editor reads {Jilo5.Schema} from a package");
        if (project["library"]?["assets"] is JsonArray { Count: > 0 })
            throw new ProjectPackageException("it names pictures that are not in it", pictures: true);
        return Read(project);
    }

    private static Document Read(JsonNode? json)
    {
        var root = json as JsonObject ?? throw new InvalidDataException("Expected a JSON object.");
        ProjectData? project = null;
        if (root["schema"] is JsonValue tag && tag.TryGetValue<string>(out var id) && id == Jilo5.Schema)
        {
            var converted = Jilo5.ToV4(root, out var library);
            var metadata = root["metadata"]!.DeepClone().AsObject();
            metadata.Remove("name"); // The editable name lives in the frame.
            project = new(metadata, library);
            root = converted;
        }
        int version = 1;  // without an envelope
        if (root.ContainsKey("schema"))
        {
            string? schema = root["schema"]?.GetValue<string>();
            bool studio = schema?.StartsWith(EarlierVersions.StudioFamily, StringComparison.Ordinal) == true;
            string family = studio ? EarlierVersions.StudioFamily : Family;
            if (schema?.StartsWith(family, StringComparison.Ordinal) != true || root.Count != 2 ||
                !int.TryParse(schema.AsSpan(family.Length), System.Globalization.NumberStyles.None, null, out version) || version < 1)
                throw new InvalidDataException("Unsupported document version or envelope.");
            if (version > (studio ? EarlierVersions.StudioLatest : Latest))
                throw new InvalidDataException($"This project was saved by a newer version of the editor ({schema}). Update the editor to open it; the file was not changed.");
            root = root["document"] as JsonObject ?? throw new InvalidDataException("Missing document.");
        }
        bool latest = version == Latest, interactive = version is 2 or 3 || (latest && root.ContainsKey("pages"));
        bool sized = version == 3 || (latest && root.ContainsKey("canvas"));
        string[] fields = !interactive ? [sized ? "canvas" : "profile", "name", "page", "layers"]
            : [sized ? "canvas" : "profile", "name", "startPage", "pages", "popups", "resources", "links", .. latest ? (string[])[] : [DocumentRules.Special]];
        string[] optional = !latest ? [] : interactive ? [DocumentRules.Special, Integrations.Field] : [Integrations.Field];
        if (root.Count != fields.Length + optional.Count(root.ContainsKey) || !fields.All(root.ContainsKey) ||
            (!interactive && (root["page"] is not JsonObject || root["layers"] is not JsonArray)) ||
            string.IsNullOrWhiteSpace(root["name"]?.GetValue<string>()) ||
            (!sized && string.IsNullOrWhiteSpace(root["profile"]?.GetValue<string>())))
            throw new InvalidDataException("Invalid document fields.");
        if (!latest) EarlierVersions.Convert(root);
        if (project is null) EarlierVersions.DropRules(root);
        return new Document(root, interactive) { Converted = !latest, Project5 = project }.SetUp();
    }

    public Document WithLinks(IEnumerable<VisualLink> links)
    {
        if (Behavior is not null)
        {
            var draft = new Draft(this);
            draft.EditFrame()["links"] = BehaviorGraph.Encode(links);
            return new Document(draft);
        }
        var updated = Snapshot();
        var screen = new JsonObject { ["page"] = updated["page"]!.DeepClone(), ["layers"] = updated["layers"]!.DeepClone() };
        var whole = Canonical(CanvasOf(updated), updated["name"]!.GetValue<string>(),
            screen["page"]!["key"]!.GetValue<string>(), new JsonArray(screen), BehaviorGraph.Encode(links));
        if (updated[Integrations.Field] is { } kept) whole[Integrations.Field] = kept.DeepClone();
        return new Document(whole, true) { Project5 = Project5 };
    }

    // A new page goes last with the next free key page-N.
    public ScreenAdded AddPage(string name) => AddScreen(name, false);

    public ScreenAdded AddPopup(string name) => AddScreen(name, true);

    // A page made anew, with its numbers
    private static JsonObject Numbered(JsonObject screen, Draft draft)
    {
        if (screen["page"]!.AsObject() is var page && Integrations.Lacks(page)) NumbersOf(draft.Screens).Make(page);
        return screen;
    }

    private ScreenAdded AddScreen(string name, bool popup)
    {
        var draft = DraftFor(popup ? nameof(AddPopup) : nameof(AddPage));
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A page needs a name.");
        if (DocumentRules.IsSpecialName(name) || draft.Screens.Any(screen => string.Equals(screen.Page["name"]?.GetValue<string>(), name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Screen name '{name}' is already used.");
        var keys = KeysOf(draft.Screens);
        ReserveLinkEnds(keys);
        string prefix = popup ? "popup" : "page";
        string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"{prefix}-{n}").First(k => !keys.Contains(k));
        draft.AddScreen(Numbered(Screen(key, name), draft), popup);
        return new(new Document(draft), key);
    }

    // Only a page can start the panel: not a popup and not the special screen.
    public Document WithStartPage(string key)
    {
        var draft = DraftFor(nameof(WithStartPage));
        if (!frame["pages"]!.AsArray().Any(screen => screen?["page"]?["key"]?.GetValue<string>() == key))
            throw new InvalidOperationException($"'{key}' is not a page.");
        draft.EditFrame()["startPage"] = key;
        return new Document(draft);
    }

    // A canvas of its own size becomes a touch panel's. Rects stay: what no longer fits is the check's to say.
    public Document WithPreset(string preset)
    {
        var draft = DraftFor(nameof(WithPreset));
        if (!Presets.TryGetValue(preset, out var size)) throw new InvalidOperationException($"Unknown canvas preset '{preset}'.");
        if (Preset is not null) throw new InvalidOperationException("The project has its canvas preset already.");
        draft.EditFrame().Remove("canvas");
        var (field, value) = Canvas(preset, size);
        draft.EditFrame().Insert(0, field, value);
        return new Document(draft);
    }

    public Document WithCanvasSize(CanvasSize size)
    {
        var draft = DraftFor(nameof(WithCanvasSize));
        if (Preset is not null) throw new InvalidOperationException("The canvas preset sets the size of this canvas.");
        draft.EditFrame()["canvas"] = Canvas(size).Value;
        return new Document(draft);
    }

    public Document WithName(string name) => Renaming(name)(this);

    // Gives any version of the document the name. Versions with one frame get one again, not a copy each (EditHistory).
    internal static Func<Document, Document> Renaming(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("A project needs a name.");
        var done = new Dictionary<JsonObject, JsonObject>(ReferenceEqualityComparer.Instance);
        return document =>
        {
            if (!done.TryGetValue(document.frame, out var named))
            {
                done[document.frame] = named = document.frame.DeepClone().AsObject();
                named["name"] = name;
            }
            return new Document(named, document.layers, document.Size, document.Behavior) { Project5 = document.Project5 };
        };
    }

    // What a panel shows when it loses its controller. Switched off, a page with something on it is kept for later.
    // How the special screen is called: null where there is none and the program makes none
    public string? SpecialName => ProjectSetup.Current.Special?.Name ?? frame[DocumentRules.Special]?["page"]?["name"]?.GetValue<string>();

    public Document WithSpecialScreen(bool enabled)
    {
        var draft = DraftFor(nameof(WithSpecialScreen));
        if (frame[DocumentRules.Special] is null)
        {
            if (!enabled) return this;
            var special = ProjectSetup.Current.Special ?? throw new InvalidOperationException("This program makes no such screen.");
            var keys = KeysOf(draft.Screens);
            ReserveLinkEnds(keys);
            var made = Screen(Enumerable.Range(1, int.MaxValue - 1).Select(n => n == 1 ? DocumentRules.Special : $"{DocumentRules.Special}-{n}").First(k => !keys.Contains(k)), special.Name);
            made.Insert(0, "enabled", true);
            draft.PutSpecial(Numbered(made, draft));
        }
        else if (!enabled && WithoutBareSpecial() is { } without) return without;
        else draft.EditFrame()[DocumentRules.Special]!["enabled"] = enabled;
        return new Document(draft);
    }

    // The document without its special screen, when switching it on again would make the same one. Where it stands on the
    // field does not count. Anything else it holds, a number of its own or a maker's data, would be lost: null.
    private Document? WithoutBareSpecial()
    {
        var draft = new Draft(this);
        if (draft.Screens[^1] is not { Layers.Count: 0 } screen) return null;
        var page = screen.Page.DeepClone().AsObject();
        page.Remove(DocumentRules.Place);
        draft.PutSpecial(null);
        var without = new Document(draft);
        // A program that makes none cannot make it again, so only one with nothing of its own goes
        if (ProjectSetup.Current.Special is null) return page.Count == 2 ? without : null;
        return JsonNode.DeepEquals(page, without.WithSpecialScreen(true).frame[DocumentRules.Special]!["page"]) ? without : null;
    }

    private Draft DraftFor(string operation) => Behavior is not null
        ? new Draft(this)
        : throw new InvalidOperationException($"{operation} needs a document with pages (version 2).");

    private static JsonObject Canonical((string Field, JsonNode Value) canvas, string name, string startPage, JsonArray pages, JsonArray links) => new()
    {
        [canvas.Field] = canvas.Value, ["name"] = name, ["startPage"] = startPage,
        ["pages"] = pages, ["popups"] = new JsonArray(), ["resources"] = new JsonArray(), ["links"] = links
    };

    private static JsonObject Screen(string key, string name) => new()
    {
        ["page"] = new JsonObject { ["key"] = key, ["name"] = name },
        ["layers"] = new JsonArray()
    };

    // A link that lost its end keeps the key for repair, so a new page or copy must not take that key over:
    // the link would silently start working with another element.
    private void ReserveLinkEnds(HashSet<string> keys, IReadOnlySet<string>? restoring = null)
    {
        if (Project5 is not null && frame.ContainsKey(Integrations.Field))
            foreach (var entry in IntegrationBindings.Entries(frame))
            {
                var target = entry.Binding["target"]!.GetValue<string>();
                if (restoring?.Contains(target) != true) keys.Add(target);
            }
        foreach (var link in Behavior?.Links ?? [])
        {
            keys.Add(link.Source);
            keys.Add(link.Target);
        }
    }

    private static HashSet<string> KeysOf(IEnumerable<DraftScreen> screens) =>
        Elements(screens).Select(element => element["key"]?.GetValue<string>()).OfType<string>().ToHashSet(StringComparer.Ordinal);

    private static Integrations.Numbers NumbersOf(IEnumerable<DraftScreen> screens) => new(Elements(screens));

    // A page and a popup are both "page" to the rules. The special screen is there while it is switched off as well.
    public IReadOnlyList<WrongNumber> WrongNumbers() => Integrations.Wrong(Parts.SelectMany(part =>
    {
        var page = part.Screen["page"]!.AsObject();
        string key = Text(page, "key") ?? "";
        return part.Layers.Select(layer => (key, Text(layer, "key"), Text(layer, "kind"), layer))
            .Prepend((key, null, ReferenceEquals(part.Screen, frame[DocumentRules.Special]) ? null : "page", page));
    }));

    private static IEnumerable<JsonObject> Elements(IEnumerable<DraftScreen> screens) => screens.SelectMany(screen => screen.Layers.Prepend(screen.Page));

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
    // dx, dy: how far the copies stand from their originals (05-070). screen: another one for the copies, in front there.
    // The buttons' arrows are copied with them (05-084).
    public LayerCopies DuplicateLayers(IReadOnlyCollection<string> layerKeys, double dx = CopyShift, double dy = CopyShift, string? screen = null)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        var keys = KeysOf(draft.Screens);
        var numbers = NumbersOf(draft.Screens);
        ReserveLinkEnds(keys);

        var copies = new Dictionary<string, string>(StringComparer.Ordinal);
        var made = new List<JsonObject>();
        var groups = GroupKeys(draft.Screens);
        int place = indexes[^1] + 1;
        foreach (var original in indexes.Select(index => owner.Layers[index]).ToList())
        {
            string key = original["key"]!.GetValue<string>();
            var copy = original.DeepClone().AsObject();
            string copyKey = Enumerable.Range(2, int.MaxValue - 2).Select(n => $"{key}-{n}").First(k => !keys.Contains(k));
            keys.Add(copyKey);
            copy["key"] = copyKey;
            copy["name"] = $"{copy["name"]?.GetValue<string>()} copy";
            if (DocumentRules.GroupNameOf(copy) is { } called) copy[DocumentRules.GroupName] = $"{called} copy";
            numbers.Give(copy);
            copy.Remove(DocumentRules.Locked);  // a copy is made to be put somewhere
            if (copy["rect"] is JsonArray { Count: 4 } rect)
            {
                Shift(rect, dx, dy);
            }
            made.Add(copy);
            copies[key] = copyKey;
        }
        Regroup(made, groups);
        var there = screen is null || screen == owner.Key ? owner : draft.Screen(screen);
        if (there != owner) place = there.Layers.Count;
        foreach (var copy in made) there.Insert(place++, copy);
        var links = (frame["links"] as JsonArray ?? []).Select(link => link!.AsObject()).Where(link => copies.ContainsKey(link["source"]!.GetValue<string>())).ToList();
        GiveLinks(draft, links, owner.Key, copies.Select(pair => (pair.Key, pair.Value, there.Key)));
        return new(new Document(draft), layerKeys.Select(key => copies[key]).ToList());
    }

    // Like PopkaStudio's remove(id): the layer goes together with its arrows, because an arrow belongs to its
    // source. Links into a screen are not touched. Undo restores both from the history by key.
    public Document DeleteLayer(string key) => DeleteLayers([key]);

    public Document DeleteLayers(IReadOnlyCollection<string> layerKeys)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        foreach (int index in indexes.Reverse()) owner.RemoveAt(index);
        var gone = layerKeys.ToHashSet(StringComparer.Ordinal);
        if (Behavior?.Links.Any(link => gone.Contains(link.Source)) == true)
        {
            var links = draft.EditFrame()["links"]!.AsArray();
            foreach (var link in links.Where(link => gone.Contains(link!["source"]!.GetValue<string>())).ToList()) links.Remove(link);
        }
        return new Document(draft);
    }

    // Like PopkaStudio's moveLayer: one command shifts the layer; keys, IDs and links stay as they are.
    // The core does not know the preset size, so bounds are left to export validation.
    public Document MoveLayer(string key, double dx, double dy) => MoveLayers([key], dx, dy);

    // The layers of one screen shift together or not at all.
    public Document MoveLayers(IReadOnlyCollection<string> layerKeys, double dx, double dy)
    {
        var draft = new Draft(this, original);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        if (indexes.Count == owner.Layers.Count && indexes.Count > 1 &&
            (placement is null || placement.Value.Index == draft.IndexOf(owner)))
        {
            var rects = new PixelRect[indexes.Count];
            bool atOrigin = true;
            for (int i = 0; i < rects.Length; i++)
            {
                var layer = owner.Layers[i];
                if ((dx, dy) != (0, 0)) RequireUnlocked(layer);
                if (layer["rect"] is not JsonArray { Count: 4 } sides)
                    throw new InvalidDataException($"Layer '{layer["key"]}' has no rect.");
                var start = Pixels.Read(sides);
                var current = placement?.Rects[i] ?? start;
                rects[i] = current with
                {
                    X = Pixels.Checked(Pixels.Round(current.X + dx)),
                    Y = Pixels.Checked(Pixels.Round(current.Y + dy))
                };
                atOrigin &= rects[i] == start;
            }
            if (atOrigin) return new Document(frame, original, Size, Behavior) { Project5 = Project5 };
            return new Document(this, draft.IndexOf(owner), owner.Key, rects);
        }
        if (placement.HasValue)
        {
            draft = new Draft(this);
            (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        }
        foreach (int index in indexes)
        {
            var layer = owner.Edit(index);
            if (layer["rect"] is not JsonArray { Count: 4 } rect)
                throw new InvalidDataException($"Layer '{layer["key"]}' has no rect.");
            if ((dx, dy) != (0, 0)) RequireUnlocked(layer);
            Shift(rect, dx, dy);
        }
        // A translation only changes the checked integer coordinates. The frame, flags,
        // resources, layer keys and behavior were validated in the source document.
        return new Document(frame, [.. draft.Screens.Select(screen => screen.Finish())], Size, Behavior) { Project5 = Project5 };
    }

    private static void Shift(JsonArray rect, double dx, double dy)
    {
        rect[0] = Pixels.Node(Pixels.Round(Pixels.Side(rect, 0) + dx));
        rect[1] = Pixels.Node(Pixels.Round(Pixels.Side(rect, 1) + dy));
    }

    // The canvas's drag and resize (05-003): the whole rect at once.
    // A control is at least 1 × 1; bounds against the preset are left to export validation, as for MoveLayer.
    public Document WithRect(string key, PixelRect rect) =>
        WithRects(new Dictionary<string, PixelRect> { [key] = rect });

    // A group moves as one edit: every rect is checked before a document comes back, so one bad rect rejects all.
    public Document WithRects(IReadOnlyDictionary<string, PixelRect> rects)
    {
        foreach (var (key, rect) in rects)
            if (rect.Width < 1 || rect.Height < 1)
                throw new InvalidOperationException($"Layer '{key}' needs a size of at least 1 × 1, not {Pixels.Text(rect.Width)} × {Pixels.Text(rect.Height)}.");
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, rects.Keys.ToList());
        foreach (int index in indexes)
        {
            var layer = owner.Layers[index];
            string key = LayerClip.KeyOf(layer);
            if (layer["rect"] is not JsonArray { Count: 4 } before)
                throw new InvalidDataException($"Layer '{key}' has no rect.");
            var rect = rects[key];
            if (Pixels.Read(before) == rect) continue;
            RequireUnlocked(layer);
            owner.Edit(index)["rect"] = Pixels.Write(rect);
        }
        return new Document(draft);
    }

    // Like PopkaStudio's move(id, targetId, above): only within one screen; the front layer is the last one,
    // so "above" puts the layer right after the target and "below" right before it.
    public Document ReorderLayer(string key, string targetKey, bool above) => ReorderLayers([key], targetKey, above);

    // The layer list's drag (05-069): the group gathers next to the target and keeps its own order. Layers already
    // there come back as this document, so the editor adds no undo step.
    public Document ReorderLayers(IReadOnlyCollection<string> layerKeys, string targetKey, bool above)
    {
        if (layerKeys.Contains(targetKey)) throw new InvalidOperationException($"Layer '{targetKey}' cannot be placed relative to itself.");
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        var (home, at) = FindLayer(draft.Screens, targetKey);
        if (home != owner) throw new InvalidOperationException($"Layer '{targetKey}' is on another screen.");
        var target = owner.Layers[at];
        var group = indexes.Select(index => owner.Layers[index]).ToList();
        var placed = owner.Layers.Except(group).ToList();
        placed.InsertRange(placed.IndexOf(target) + (above ? 1 : 0), group);
        if (placed.SequenceEqual(owner.Layers)) return this;
        owner.Order(placed);
        return new Document(draft);
    }

    // Like GUI Designer's Cut → Paste (keep IDs the same) between a page and a popup: Control ID, name and rect stay.
    // The key and Object ID stay too, so links follow the layer. IDs are already unique in the document, so no
    // conflict can arise. index is the layer's final place in the target screen.
    public Document MoveLayerToScreen(string key, string screenKey, int index)
    {
        var draft = new Draft(this);
        var (owner, from) = FindLayer(draft.Screens, key);
        var target = draft.Screen(screenKey);
        int count = target.Layers.Count - (target == owner ? 1 : 0);
        if (index < 0 || index > count)
            throw new InvalidOperationException($"Index {index} is outside 0–{count} in screen '{screenKey}'.");
        var layer = owner.Layers[from];
        if (target != owner) RequireUnlocked(layer);
        owner.RemoveAt(from);
        target.Insert(index, layer);
        return new Document(draft);
    }

    // The group goes to the front of the target screen and keeps its own stacking order; identity stays as above.
    public Document MoveLayersToScreen(IReadOnlyCollection<string> layerKeys, string screenKey)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        var target = draft.Screen(screenKey);
        var moving = indexes.Select(index => owner.Layers[index]).ToList();
        if (target != owner) moving.ForEach(RequireUnlocked);
        foreach (int index in indexes.Reverse()) owner.RemoveAt(index);
        foreach (var layer in moving) target.Insert(target.Layers.Count, layer);
        return new Document(draft);
    }

    // One step forward or backward: each layer passes its neighbour unless that one belongs to the group too,
    // so the group keeps its own order and stops together at the front or the back.
    public Document StepLayers(IReadOnlyCollection<string> layerKeys, bool forward)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        var layers = owner.Layers.ToList();
        var group = indexes.Select(index => layers[index]).ToHashSet();
        int step = forward ? 1 : -1;
        foreach (int index in forward ? indexes.Reverse() : indexes)
        {
            int next = index + step;
            if (next < 0 || next >= layers.Count || group.Contains(layers[next])) continue;
            (layers[index], layers[next]) = (layers[next], layers[index]);
        }
        owner.Order(layers);
        return new Document(draft);
    }

    // Illustrator's Bring to Front and Send to Back (05-014): the selected layers go to one end of their screen's stack
    // and keep their own order. Layers already there come back as this document, so the editor adds no undo step.
    public Document StackLayers(IReadOnlyCollection<string> layerKeys, bool front)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        var layers = owner.Layers.ToList();
        var group = indexes.Select(index => layers[index]).ToHashSet();
        var stacked = layers.OrderBy(layer => group.Contains(layer) == front).ToList();    // OrderBy is stable
        if (stacked.SequenceEqual(layers)) return this;
        owner.Order(stacked);
        return new Document(draft);
    }

    // Figma's alignment by selection (05-010): two or more layers of one screen line up inside their common frame;
    // a single layer lines up with its screen, as Figma aligns one layer to its parent frame. Size, keys, IDs and links stay. A group already in line
    // comes back as this document, so the editor adds no undo step.
    // toScreen: the layers go to the screen's edge or centre as one group and keep their places to each other, as GUI
    // Designer's Align Page and Figma's Shift+click (05-057; until then each layer went there by itself)
    // keyObject (05-136): one of them, which stays: here and below the others are arranged by it, as Illustrator's key object.
    // By the screen all of them go together, so there it says nothing.
    public Document AlignLayers(IReadOnlyCollection<string> layerKeys, LayerAlign align, bool toScreen = false, string? keyObject = null)
    {
        var rects = GroupRects(layerKeys);
        var own = keyObject is null ? (PixelRect?)null : RectIn(rects, keyObject);
        var frame = !toScreen && own is { } held ? held : toScreen || rects.Count == 1 ? new PixelRect(0, 0, Size.Width, Size.Height) : LayerGeometry.Bounds(rects.Values)!.Value;
        if (!toScreen) return Placed(rects, rects.Values.Select(rect => LayerGeometry.Align(rect, frame, align)));
        var group = LayerGeometry.Bounds(rects.Values)!.Value;
        var there = LayerGeometry.Align(group, frame, align);
        return Placed(rects, rects.Values.Select(rect => rect with { X = rect.X + there.X - group.X, Y = rect.Y + there.Y - group.Y }));
    }

    // Equal gaps along one axis (05-010). Without a gap the outer layers hold the common frame and the ones between
    // them move, so it takes three; with a gap the first layer stays. With a key object the gaps are the same and it stays.
    public Document SpaceLayers(IReadOnlyCollection<string> layerKeys, LayerAxis axis, double? gap = null, string? keyObject = null)
    {
        var rects = GroupRects(layerKeys);
        int least = gap is null ? 3 : 2, most = axis == LayerAxis.Horizontal ? Size.Width : Size.Height;
        if (rects.Count < least) throw new InvalidOperationException($"Equal spacing needs at least {least} layers.");
        if (gap < 0 || gap > most) throw new InvalidOperationException($"The gap must be a number of pixels from 0 to {most}.");
        return Placed(rects, Around(rects, LayerGeometry.Space([.. rects.Values], axis, gap), keyObject));
    }

    // GUI Designer's Increase and Decrease (05-057): every gap by so many pixels, the first layer or the key object stays
    public Document StepGaps(IReadOnlyCollection<string> layerKeys, LayerAxis axis, double by, string? keyObject = null)
    {
        var rects = GroupRects(layerKeys);
        int most = axis == LayerAxis.Horizontal ? Size.Width : Size.Height;
        if (rects.Count < 2) throw new InvalidOperationException("A gap needs at least 2 layers.");
        if (by < -most || by > most) throw new InvalidOperationException($"The step must be a number of pixels from -{most} to {most}.");
        return Placed(rects, Around(rects, LayerGeometry.StepGaps([.. rects.Values], axis, by), keyObject));
    }

    // A row, a column or a grid of scattered layers (05-058)
    public Document TidyLayers(IReadOnlyCollection<string> layerKeys, TidyShape shape)
    {
        var rects = GroupRects(layerKeys);
        if (rects.Count < 2) throw new InvalidOperationException("There is nothing to tidy in fewer than 2 layers.");
        return Placed(rects, LayerGeometry.Tidy([.. rects.Values], shape, Size.Width, Size.Height)
            ?? throw new InvalidOperationException("The layers do not fit the screen that way."));
    }

    // The layers stretched together into a new common frame (05-061)
    public Document ScaleLayers(IReadOnlyCollection<string> layerKeys, PixelRect frame)
    {
        var rects = GroupRects(layerKeys);
        if (rects.Count < 2) throw new InvalidOperationException("Stretching together needs at least 2 layers.");
        if (frame.Width < 1 || frame.Height < 1) throw new InvalidOperationException($"The frame needs a size of at least 1 × 1, not {frame.Width} × {frame.Height}.");
        return Placed(rects, LayerGeometry.Scale([.. rects.Values], frame));
    }

    // The width, the height or both (no axis) of one of the layers for all of them (05-037, GUI Designer's Layout →
    // Sizing); their top left corners stay
    public Document MatchLayers(IReadOnlyCollection<string> layerKeys, string like, LayerAxis? axis)
    {
        var rects = GroupRects(layerKeys);
        if (rects.Count < 2) throw new InvalidOperationException("The same size needs at least 2 layers.");
        var model = RectIn(rects, like);
        return Placed(rects, rects.Values.Select(rect => rect with
        {
            Width = axis == LayerAxis.Vertical ? rect.Width : model.Width, Height = axis == LayerAxis.Horizontal ? rect.Height : model.Height
        }));
    }

    private static PixelRect RectIn(OrderedDictionary<string, PixelRect> rects, string key) =>
        rects.TryGetValue(key, out var rect) ? rect : throw new InvalidOperationException($"Layer '{key}' is not one of the layers given.");

    // The new places moved together so that the key object is where it was
    private static IEnumerable<PixelRect> Around(OrderedDictionary<string, PixelRect> rects, IReadOnlyList<PixelRect> places, string? keyObject)
    {
        if (keyObject is null) return places;
        var from = RectIn(rects, keyObject);
        var to = places[rects.IndexOf(keyObject)];
        return places.Select(rect => rect with { X = rect.X + from.X - to.X, Y = rect.Y + from.Y - to.Y });
    }

    // The group's rects in document order
    private OrderedDictionary<string, PixelRect> GroupRects(IReadOnlyCollection<string> layerKeys)
    {
        var (owner, indexes) = FindGroup(new Draft(this).Screens, layerKeys);
        var rects = new OrderedDictionary<string, PixelRect>();
        foreach (var layer in indexes.Select(index => owner.Layers[index]))
        {
            string key = LayerClip.KeyOf(layer);
            if (layer["rect"] is not JsonArray { Count: 4 }) throw new InvalidDataException($"Layer '{key}' has no rect.");
            rects[key] = LayerClip.RectOf(layer);
        }
        return rects;
    }

    // A group that already stands there comes back as this document
    private Document Placed(OrderedDictionary<string, PixelRect> rects, IEnumerable<PixelRect> places)
    {
        var placed = rects.Keys.Zip(places).ToDictionary(pair => pair.First, pair => pair.Second);
        return placed.All(pair => rects[pair.Key] == pair.Value) ? this : WithRects(placed);
    }

    // Page keys are not layers: only layer lists are searched.
    private static (DraftScreen Screen, int Index) FindLayer(IReadOnlyList<DraftScreen> screens, string key)
    {
        foreach (var screen in screens)
            for (int i = 0; i < screen.Layers.Count; i++)
                if (screen.Layers[i]["key"]?.GetValue<string>() == key) return (screen, i);
        throw new InvalidOperationException($"Unknown layer '{key}'.");
    }

    // A group lives on one screen. The indexes come back in stacking order, whatever order the keys are in.
    private static (DraftScreen Screen, IReadOnlyList<int> Indexes) FindGroup(IReadOnlyList<DraftScreen> screens, IReadOnlyCollection<string> keys)
    {
        if (keys.Count == 0) throw new InvalidOperationException("No layers are given.");
        var (owner, _) = FindLayer(screens, keys.First());
        var wanted = keys.ToHashSet(StringComparer.Ordinal);
        var indexes = new List<int>();
        for (int i = 0; i < owner.Layers.Count; i++)
            if (owner.Layers[i]["key"]?.GetValue<string>() is { } key && wanted.Contains(key)) indexes.Add(i);
        if (indexes.Count == wanted.Count) return (owner, indexes);
        foreach (var key in wanted)
            if (FindLayer(screens, key).Screen != owner) throw new InvalidOperationException($"Layer '{key}' is on another screen.");
        throw new InvalidDataException("Layer keys are not unique.");
    }
}

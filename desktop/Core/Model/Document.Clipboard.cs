using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// Layers on the clipboard (05-075): their records as they were, back to front. Origin is the editor they were taken in;
// Links are the arrows that start at the layers, Screen is where they lay: both for a paste into the same project.
public sealed class LayerClip
{
    private const string Schema = "jilo/layers-2";
    private const string InstanceSchema = "jilo/layers-3";
    internal bool HasInstances { get; init; }
    internal string? CutToken { get; set; }

    public string Origin { get; }
    internal IReadOnlyList<JsonObject> Layers { get; }
    internal IReadOnlyList<JsonObject> Links { get; }
    internal string? Screen { get; }
    public int Count => Layers.Count;
    public PixelRect Bounds { get; }

    internal LayerClip(string origin, IEnumerable<JsonObject> layers, IEnumerable<JsonObject> links, string? screen)
    {
        (Origin, Layers, Links, Screen) = (origin, [.. layers], [.. links], screen);
        if (Layers.Count == 0 || !Layers.All(Sound)) throw new InvalidDataException("These are not layers copied in the editor.");
        Bounds = LayerGeometry.Bounds(Layers.Select(RectOf))!.Value;
    }

    internal static string KeyOf(JsonObject layer) => layer["key"]!.GetValue<string>();

    internal static PixelRect RectOf(JsonObject layer)
    {
        return Pixels.Read(layer["rect"]!.AsArray());
    }

    public string Write()
    {
        var root = new JsonObject
        {
            ["schema"] = HasInstances ? InstanceSchema : Schema, ["origin"] = Origin, ["screen"] = Screen,
            ["layers"] = new JsonArray([.. Layers.Select(layer => layer.DeepClone())]),
            ["links"] = new JsonArray([.. Links.Select(link => link.DeepClone())])
        };
        if (CutToken is not null) root["cut"] = CutToken;
        return root.ToJsonString();
    }

    // Any program can write to the clipboard, so what is not a clip of the editor is null and never reaches a document
    public static LayerClip? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            if (JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject root) return null;
            // Of this version alone: a project is kept for years, the clipboard for a minute (05-112, B5)
            var schema = root["schema"]?.GetValue<string>();
            if (schema is not (Schema or InstanceSchema)) return null;
            if (schema == InstanceSchema && !root["layers"]!.AsArray().Any(item =>
                item is JsonObject layer && layer["component"] is JsonValue reference &&
                reference.TryGetValue<string>(out var key) && DocumentRules.IsKey(key))) return null;
            return new(root["origin"]!.GetValue<string>(), root["layers"]!.AsArray().Select(layer => layer!.AsObject()), root["links"]!.AsArray().Select(link => link!.AsObject()),
                root["screen"]?.GetValue<string>()) { HasInstances = schema == InstanceSchema, CutToken = root["cut"]?.GetValue<string>() };
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or InvalidOperationException or NullReferenceException or FormatException) { return null; }
    }

    private static bool Sound(JsonObject layer) =>
        layer["key"] is JsonValue key && key.TryGetValue(out string? name) && DocumentRules.IsKey(name) &&
        layer["kind"] is JsonValue kind && kind.TryGetValue(out string? type) && ControlCatalog.Find(type) is not null &&
        layer["rect"] is JsonArray { Count: 4 } rect && rect.All(side => Pixels.TryRead(side, out _)) &&
        Pixels.Read(rect) is { Width: > 0, Height: > 0 };
}

public sealed partial class Document
{
    public LayerClip TakeLayers(IReadOnlyCollection<string> layerKeys, string origin)
    {
        var (owner, indexes) = FindGroup(new Draft(this).Screens, layerKeys);
        var taken = layerKeys.ToHashSet(StringComparer.Ordinal);
        var links = (frame["links"] as JsonArray ?? []).Select(link => link!.AsObject()).Where(link => taken.Contains(link["source"]!.GetValue<string>()));
        return new(origin, indexes.Select(index => owner.Layers[index].DeepClone().AsObject()), links.Select(link => link.DeepClone().AsObject()).ToList(), owner.Key)
        {
            HasInstances = Library5 is not null && indexes.Any(index => owner.Layers[index].ContainsKey("component"))
        };
    }

    // A copy does what its original does (05-084): each gets the original's arrows, in their order. A button that closes
    // the popup it lies on closes the popup its copy lies on. An arrow whose screen is gone is left out.
    private static void GiveLinks(Draft draft, IReadOnlyList<JsonObject> links, string? from, IEnumerable<(string Original, string Copy, string Screen)> copies)
    {
        if (links.Count == 0 || draft.Frame["links"] is null) return;
        var keys = KeysOf(draft.Screens);
        foreach (var link in draft.Frame["links"]!.AsArray()) keys.Add(link!["key"]!.GetValue<string>());
        var popups = draft.Frame["popups"]!.AsArray().Select(popup => popup!["page"]!["key"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var screens = draft.Screens.Select(screen => screen.Key).ToHashSet(StringComparer.Ordinal);
        int n = 0;
        foreach (var (original, copy, screen) in copies)
            foreach (var link in links.Where(link => link["source"]!.GetValue<string>() == original && screens.Contains(link["target"]!.GetValue<string>())))
            {
                var given = link.DeepClone().AsObject();
                // Cut layers that kept their key come back with the same arrows
                if (original != copy || !keys.Add(given["key"]!.GetValue<string>()))
                {
                    do n++; while (!keys.Add($"link-{n}"));
                    given["key"] = $"link-{n}";
                }
                given["source"] = copy;
                if (original != copy && given["action"]!.GetValue<string>() == "hidePopup" && given["target"]!.GetValue<string>() == from && popups.Contains(screen))
                    given["target"] = screen;
                draft.EditFrame()["links"]!.AsArray().Add(given);
            }
    }

    // The clip's layers in front on each of the screens, dx, dy from where they were. A layer keeps its key and
    // numbers while they are free, as GUI Designer's "keep IDs the same", and takes the next free ones otherwise. So
    // cut layers come back as they were, and a second paste of them, or a copy beside the original, gets its own.
    // home: the clip was taken in this project, so its links know their screens and every pasted button gets them.
    public LayerCopies PasteLayers(LayerClip clip, IReadOnlyCollection<string> screenKeys, double dx = 0, double dy = 0, bool home = false)
        => PasteLayers(clip, screenKeys, dx, dy, home, null);

    internal LayerCopies PasteLayers(LayerClip clip, IReadOnlyCollection<string> screenKeys, double dx, double dy, bool home, IReadOnlySet<string>? restoring)
    {
        if (screenKeys.Count == 0) throw new InvalidOperationException("No screens are given.");
        var draft = new Draft(this);
        var screens = draft.Screens;
        var keys = KeysOf(screens);
        var numbers = NumbersOf(screens);
        ReserveLinkEnds(keys, home ? restoring : null);
        foreach (var link in Behavior?.Links ?? []) keys.Add(link.Key);
        foreach (var link in clip.Links) keys.Add(link["key"]!.GetValue<string>());  // these come back with their layers
        var groups = GroupKeys(screens);
        var resources = (frame["resources"] as JsonArray ?? []).Select(resource => resource!["key"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var made = new List<string>();
        var pasted = new List<(string Original, string Copy, string Screen)>();
        foreach (string screenKey in screenKeys)
        {
            var target = draft.Screen(screenKey);
            var copies = new List<JsonObject>();
            foreach (var original in clip.Layers)
            {
                var copy = original.DeepClone().AsObject();
                if (copy.ContainsKey("component") || copy.ContainsKey("overrides"))
                {
                    if (!clip.HasInstances && Project5 is not null)
                        throw new InvalidOperationException("Copied fields conflict with component properties.");
                    // The clipboard carries the resolved appearance. A foreign project may have no
                    // library, or the same component key may stand for a different definition.
                    if (clip.HasInstances && home && copy["component"] is JsonValue component && component.TryGetValue<string>(out var componentKey) &&
                        Library5 is { } library && library.Contains(componentKey))
                        library.Resolve(copy);
                    else if (clip.HasInstances)
                    {
                        copy.Remove("component");
                        copy.Remove("overrides");
                    }
                }
                string key = LayerClip.KeyOf(copy);
                if (!keys.Add(key)) keys.Add(key = Enumerable.Range(2, int.MaxValue - 2).Select(n => $"{LayerClip.KeyOf(original)}-{n}").First(k => !keys.Contains(k)));
                copy["key"] = key;
                numbers.Give(copy, keep: true);
                numbers.Make(copy);  // from a project that gives none
                copy.Remove(DocumentRules.Locked);  // as a duplicate: pasted to be put somewhere
                var rect = LayerClip.RectOf(copy);
                copy["rect"] = Pixels.Write(rect with { X = rect.X + dx, Y = rect.Y + dy });
                // A picture belongs to its project: without it the state shows its fill
                foreach (var (_, state) in copy["states"] as JsonObject ?? [])
                    if (state is JsonObject look && look["image"]?.GetValue<string>() is { } image && !resources.Contains(image)) look.Remove("image");
                copies.Add(copy);
                made.Add(key);
                pasted.Add((LayerClip.KeyOf(original), key, screenKey));
            }
            Regroup(copies, groups);
            foreach (var copy in copies) target.Insert(target.Layers.Count, copy);
        }
        if (home) GiveLinks(draft, clip.Links, clip.Screen, pasted);
        return new(new Document(draft), made);
    }

    // ---------- Groups (05-076) ----------

    // Layers that are taken together on the canvas. Only for the work in the editor, as a lock is: GDL has no groups of
    // controls, and the stack stays as it was, so grouping never changes what the panel shows.
    public Document GroupLayers(IReadOnlyCollection<string> layerKeys)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        if (indexes.Count < 2) throw new InvalidOperationException("A group needs two or more layers.");
        string? now = DocumentRules.GroupOf(owner.Layers[indexes[0]]);
        if (now is not null && owner.Layers.Count(layer => DocumentRules.GroupOf(layer) == now) == indexes.Count && indexes.All(index => DocumentRules.GroupOf(owner.Layers[index]) == now)) return this;
        string group = NextGroup(GroupKeys(draft.Screens));
        // A named group taken whole lends its name to the one it becomes a part of, unless there are two such names
        var names = indexes.Select(index => owner.Layers[index]).Where(layer => DocumentRules.GroupOf(layer) is not null).GroupBy(layer => DocumentRules.GroupOf(layer)!)
            .Where(whole => whole.Count() == owner.Layers.Count(layer => DocumentRules.GroupOf(layer) == whole.Key)).Select(whole => DocumentRules.GroupNameOf(whole.First())).OfType<string>().ToList();
        foreach (int index in indexes)
        {
            var layer = owner.Edit(index);
            layer[DocumentRules.Group] = group;
            if (names is [var name]) layer[DocumentRules.GroupName] = name; else layer.Remove(DocumentRules.GroupName);
        }
        return new Document(draft);
    }

    // The name of the one group the layers belong to, for all of it. The name it has by its key is not written down.
    public Document NameGroup(IReadOnlyCollection<string> layerKeys, string name)
    {
        name = name.Trim();
        if (name.Length == 0) throw new InvalidOperationException("Enter a name for the group.");
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        if (indexes.Select(index => DocumentRules.GroupOf(owner.Layers[index])).Distinct().ToList() is not [{ } group]) throw new InvalidOperationException("The layers are not in one group.");
        string? given = name == DocumentRules.TitleOf(group) ? null : name;
        var members = Enumerable.Range(0, owner.Layers.Count).Where(i => DocumentRules.GroupOf(owner.Layers[i]) == group && DocumentRules.GroupNameOf(owner.Layers[i]) != given).ToList();
        if (members.Count == 0) return this;
        foreach (int i in members)
            if (given is null) owner.Edit(i).Remove(DocumentRules.GroupName); else owner.Edit(i)[DocumentRules.GroupName] = given;
        return new Document(draft);
    }

    // Every group one of the layers belongs to, whole
    public Document UngroupLayers(IReadOnlyCollection<string> layerKeys)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        var gone = indexes.Select(index => DocumentRules.GroupOf(owner.Layers[index])).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (gone.Count == 0) return this;
        for (int i = 0; i < owner.Layers.Count; i++)
            if (DocumentRules.GroupOf(owner.Layers[i]) is { } group && gone.Contains(group))
            {
                var layer = owner.Edit(i);
                layer.Remove(DocumentRules.Group);
                layer.Remove(DocumentRules.GroupName);
            }
        return new Document(draft);
    }

    private static HashSet<string> GroupKeys(IEnumerable<DraftScreen> screens) =>
        screens.SelectMany(screen => screen.Layers).Select(DocumentRules.GroupOf).OfType<string>().ToHashSet(StringComparer.Ordinal);

    private static string NextGroup(HashSet<string> used) => Enumerable.Range(1, int.MaxValue - 1).Select(n => $"group-{n}").First(key => !used.Contains(key));

    // Copies are a group of their own, not more members of the first one; a member copied alone belongs to none
    private static void Regroup(IReadOnlyList<JsonObject> copies, HashSet<string> used)
    {
        foreach (var members in copies.Where(copy => DocumentRules.GroupOf(copy) is not null).GroupBy(copy => DocumentRules.GroupOf(copy)!).ToList())
        {
            string group = used.Contains(members.Key) ? NextGroup(used) : members.Key;
            bool several = members.Count() > 1;
            foreach (var copy in members.ToList())
                if (several) copy[DocumentRules.Group] = group;
                else
                {
                    copy.Remove(DocumentRules.Group);
                    copy.Remove(DocumentRules.GroupName);
                }
            if (several) used.Add(group);
        }
    }
}

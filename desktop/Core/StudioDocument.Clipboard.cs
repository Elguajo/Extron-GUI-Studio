using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

// Layers on the clipboard (05-075): their records as they were, back to front. Origin is the editor they were taken in;
// Links are the arrows that left with cut layers, for the way back into the same project.
public sealed class LayerClip
{
    private const string Schema = "extron-studio/layers-1";

    public string Origin { get; }
    internal IReadOnlyList<JsonObject> Layers { get; }
    internal IReadOnlyList<JsonObject> Links { get; }
    public int Count => Layers.Count;
    public PixelRect Bounds { get; }

    internal LayerClip(string origin, IEnumerable<JsonObject> layers, IEnumerable<JsonObject> links)
    {
        (Origin, Layers, Links) = (origin, [.. layers], [.. links]);
        if (Layers.Count == 0 || !Layers.All(Sound)) throw new InvalidDataException("These are not layers of Studio.");
        Bounds = LayerGeometry.Bounds(Layers.Select(RectOf))!.Value;
    }

    internal static string KeyOf(JsonObject layer) => layer["key"]!.GetValue<string>();

    internal static PixelRect RectOf(JsonObject layer)
    {
        var rect = layer["rect"]!.AsArray();
        return new(rect[0]!.GetValue<int>(), rect[1]!.GetValue<int>(), rect[2]!.GetValue<int>(), rect[3]!.GetValue<int>());
    }

    public string Write() => new JsonObject
    {
        ["schema"] = Schema, ["origin"] = Origin,
        ["layers"] = new JsonArray([.. Layers.Select(layer => layer.DeepClone())]),
        ["links"] = new JsonArray([.. Links.Select(link => link.DeepClone())])
    }.ToJsonString();

    // Any program can write to the clipboard, so what is not a clip of Studio is null and never reaches a document
    public static LayerClip? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            if (JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false }) is not JsonObject root ||
                root["schema"]?.GetValue<string>() != Schema) return null;
            return new(root["origin"]!.GetValue<string>(), root["layers"]!.AsArray().Select(layer => layer!.AsObject()), root["links"]!.AsArray().Select(link => link!.AsObject()));
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or InvalidOperationException or NullReferenceException or FormatException) { return null; }
    }

    private static bool Sound(JsonObject layer) =>
        layer["key"] is JsonValue key && key.TryGetValue(out string? name) && StudioRules.IsKey(name) &&
        layer["kind"] is JsonValue kind && kind.TryGetValue(out string? type) && ControlCatalog.Find(type) is not null &&
        Id(layer["objectId"]) && (layer["controlId"] is null || Id(layer["controlId"])) &&
        layer["rect"] is JsonArray { Count: 4 } rect && rect.All(side => side is JsonValue value && value.TryGetValue(out int _)) &&
        rect[2]!.GetValue<int>() > 0 && rect[3]!.GetValue<int>() > 0;

    private static bool Id(JsonNode? node) => node is JsonValue value && value.TryGetValue(out int id) && id is >= 1 and <= 65535;
}

public sealed partial class StudioDocument
{
    // cut: the arrows that start at the layers go along, as DeleteLayers will take them away
    public LayerClip TakeLayers(IReadOnlyCollection<string> layerKeys, string origin, bool cut = false)
    {
        var copy = Snapshot();
        var (owner, indexes) = FindGroup(Screens(copy), layerKeys);
        var gone = layerKeys.ToHashSet(StringComparer.Ordinal);
        var links = cut && copy["links"] is JsonArray all ? all.Select(link => link!.AsObject()).Where(link => gone.Contains(link["source"]!.GetValue<string>())) : [];
        return new(origin, indexes.Select(index => owner[index]!.DeepClone().AsObject()), links.Select(link => link.DeepClone().AsObject()).ToList());
    }

    // The clip's layers in front on each of the screens, dx, dy from where they were. A layer keeps its key, Object ID and
    // Control ID while they are free, as GUI Designer's "keep IDs the same", and takes the next free ones otherwise. So
    // cut layers come back as they were, and a second paste of them, or a copy beside the original, gets its own.
    // home: the clip was taken in this project, so its links know their screens; they follow the layers that kept their key.
    public LayerCopies PasteLayers(LayerClip clip, IReadOnlyCollection<string> screenKeys, int dx = 0, int dy = 0, bool home = false)
    {
        if (screenKeys.Count == 0) throw new InvalidOperationException("No screens are given.");
        var updated = Snapshot();
        var screens = Screens(updated);
        var (keys, objects, controls) = Identities(screens);
        ReserveLinkEnds(keys);
        foreach (var link in Behavior?.Links ?? []) keys.Add(link.Key);
        var groups = GroupKeys(screens);
        var resources = (updated["resources"] as JsonArray ?? []).Select(resource => resource!["key"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        var made = new List<string>();
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (string screenKey in screenKeys)
        {
            var target = screens.FirstOrDefault(screen => screen["page"]?["key"]?.GetValue<string>() == screenKey)
                ?? throw new InvalidOperationException($"Unknown screen '{screenKey}'.");
            var copies = new List<JsonObject>();
            foreach (var original in clip.Layers)
            {
                var copy = original.DeepClone().AsObject();
                string key = LayerClip.KeyOf(copy);
                if (keys.Add(key)) kept.Add(key);
                else keys.Add(key = Enumerable.Range(2, int.MaxValue - 2).Select(n => $"{LayerClip.KeyOf(original)}-{n}").First(k => !keys.Contains(k)));
                copy["key"] = key;
                copy["objectId"] = Own(objects, copy["objectId"]!, "Object ID");
                if (copy["controlId"] is { } control) copy["controlId"] = Own(controls, control, "Control ID");
                copy.Remove(StudioRules.Locked);  // as a duplicate: pasted to be put somewhere
                var rect = LayerClip.RectOf(copy);
                copy["rect"] = new JsonArray(checked(rect.X + dx), checked(rect.Y + dy), rect.Width, rect.Height);
                // A picture belongs to its project: without it the state shows its fill
                foreach (var (_, state) in copy["states"] as JsonObject ?? [])
                    if (state is JsonObject look && look["image"]?.GetValue<string>() is { } image && !resources.Contains(image)) look.Remove("image");
                copies.Add(copy);
                made.Add(key);
            }
            Regroup(copies, groups);
            foreach (var copy in copies) target["layers"]!.AsArray().Add(copy);
        }
        if (home && updated["links"] is JsonArray links)
        {
            var there = screens.Select(screen => screen["page"]!["key"]!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
            foreach (var link in clip.Links.Where(link => kept.Contains(link["source"]!.GetValue<string>()) && there.Contains(link["target"]!.GetValue<string>())))
            {
                var back = link.DeepClone().AsObject();
                if (!keys.Add(back["key"]!.GetValue<string>()))
                {
                    string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"link-{n}").First(k => !keys.Contains(k));
                    keys.Add(key);
                    back["key"] = key;
                }
                links.Add(back);
            }
        }
        return new(new StudioDocument(updated, Behavior is not null), made);

        static int Own(HashSet<int> used, JsonNode original, string field)
        {
            int id = original.GetValue<int>();
            if (used.Add(id)) return id;
            used.Add(id = Allocate(used, original, field));
            return id;
        }
    }

    // ---------- Groups (05-076) ----------

    // Layers that are taken together on the canvas. Only for the work in the editor, as a lock is: GDL has no groups of
    // controls, and the stack stays as it was, so grouping never changes what the panel shows.
    public StudioDocument GroupLayers(IReadOnlyCollection<string> layerKeys)
    {
        var updated = Snapshot();
        var screens = Screens(updated);
        var (owner, indexes) = FindGroup(screens, layerKeys);
        if (indexes.Count < 2) throw new InvalidOperationException("A group needs two or more layers.");
        string? now = StudioRules.GroupOf(owner[indexes[0]]);
        if (now is not null && owner.Count(layer => StudioRules.GroupOf(layer) == now) == indexes.Count && indexes.All(index => StudioRules.GroupOf(owner[index]) == now)) return this;
        string group = NextGroup(GroupKeys(screens));
        foreach (int index in indexes) owner[index]![StudioRules.Group] = group;
        return new StudioDocument(updated, Behavior is not null);
    }

    // Every group one of the layers belongs to, whole
    public StudioDocument UngroupLayers(IReadOnlyCollection<string> layerKeys)
    {
        var updated = Snapshot();
        var (owner, indexes) = FindGroup(Screens(updated), layerKeys);
        var gone = indexes.Select(index => StudioRules.GroupOf(owner[index])).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (gone.Count == 0) return this;
        foreach (var layer in owner.Where(layer => StudioRules.GroupOf(layer) is { } group && gone.Contains(group))) layer!.AsObject().Remove(StudioRules.Group);
        return new StudioDocument(updated, Behavior is not null);
    }

    private static HashSet<string> GroupKeys(List<JsonObject> screens) =>
        screens.SelectMany(screen => screen["layers"]!.AsArray()).Select(StudioRules.GroupOf).OfType<string>().ToHashSet(StringComparer.Ordinal);

    private static string NextGroup(HashSet<string> used) => Enumerable.Range(1, int.MaxValue - 1).Select(n => $"group-{n}").First(key => !used.Contains(key));

    // Copies are a group of their own, not more members of the first one; a member copied alone belongs to none
    private static void Regroup(IReadOnlyList<JsonObject> copies, HashSet<string> used)
    {
        foreach (var members in copies.Where(copy => StudioRules.GroupOf(copy) is not null).GroupBy(copy => StudioRules.GroupOf(copy)!).ToList())
        {
            string group = used.Contains(members.Key) ? NextGroup(used) : members.Key;
            bool several = members.Count() > 1;
            foreach (var copy in members.ToList())
                if (several) copy[StudioRules.Group] = group; else copy.Remove(StudioRules.Group);
            if (several) used.Add(group);
        }
    }
}

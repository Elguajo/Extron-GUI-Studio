using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Editor.Core.Model;

public readonly record struct CanvasSize(int Width, int Height);

// What a version 2 document must satisfy before it is used. The rules mirror the GDL format checked in
// GUI Designer (EXUI v1/v2 of the exporter, E-016): known preset, the special screen on its own,
// unique screen names, three button states and resources declared once and referenced by key.
internal static partial class DocumentRules
{
    // Where the special screen (SpecialScreen) stands in a project. The word is version 2's.
    public const string Special = "offline";
    // Kept for it whether there is one or not, or switching it on could fail
    public static bool IsSpecialName(string name) => string.Equals(name, ProjectSetup.Current.Special?.Name, StringComparison.OrdinalIgnoreCase);
    public static readonly string[] Roles = ["normal", "feedback", "pressed"];

    // Panel size comes from the preset and is never stored, so a page cannot disagree with its panel (E-017).
    public static IReadOnlyDictionary<string, CanvasSize> Presets { get; } = new Dictionary<string, CanvasSize>(StringComparer.Ordinal)
    {
        // A project keeps the key alone, so a size once given to a key stays
        ["landscape"] = new(1280, 800), ["portrait"] = new(320, 480), ["wide"] = new(1920, 1080), ["tablet"] = new(1024, 768)
    }.AsReadOnly();

    [GeneratedRegex("^[a-z][a-z0-9]*([.-][a-z0-9]+)*$")]
    private static partial Regex KeyPattern();

    [GeneratedRegex("^assets/[a-z0-9-]{1,64}\\.png$")]
    private static partial Regex FilePattern();

    // What the user set on a layer for the work in the editor (05-071). A layer has the field only while it is on, so a
    // project that uses neither is written as before.
    public const string Locked = "locked", Hidden = "hidden";

    // The same for layers taken together on the canvas (05-076)
    public const string Group = "group";
    // What the user called the group (05-145), the same on each of its layers, so a copy carries it along. Without the
    // field the group is named by its key: a project whose groups were not renamed is written as before.
    public const string GroupName = "groupName";

    // Where the user put a screen on the canvas (05-084)
    public const string Place = "place";

    public static void CheckPlace(JsonNode? page)
    {
        if (page is not JsonObject screen || !screen.TryGetPropertyValue(Place, out var place)) return;
        if (place is not JsonArray { Count: 2 } at || !at.All(side => side is JsonValue value && value.TryGetValue(out int pixels) && Math.Abs((long)pixels) <= ScreenMap.Farthest))
            throw new InvalidDataException($"'{Place}' of screen '{screen["key"]}' is not two numbers.");
    }

    public static string? GroupOf(JsonNode? layer) => Text(layer, Group);

    // "group-16" is "Group 16"
    public static string TitleOf(string group) => group.StartsWith("group-", StringComparison.Ordinal) ? "Group " + group["group-".Length..] : group;

    public static string? GroupNameOf(JsonNode? layer) => Text(layer, GroupName);

    public static bool Is(JsonNode? layer, string flag) => layer?[flag] is JsonValue value && value.GetValueKind() == JsonValueKind.True;

    public static void CheckPage(JsonNode? page)
    {
        CheckPlace(page);
        if (page is JsonObject one) Integrations.Check(one);
    }

    public static void CheckFlags(JsonObject layer)
    {
        Integrations.Check(layer);
        foreach (string flag in (ReadOnlySpan<string>)[Locked, Hidden])
            if (layer.TryGetPropertyValue(flag, out var value) && value?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException($"'{flag}' of layer '{layer["key"]}' is not true or false.");
        if (layer.ContainsKey(Group) && !IsKey(GroupOf(layer))) throw new InvalidDataException($"'{Group}' of layer '{layer["key"]}' is not a key.");
        if (layer.ContainsKey(GroupName) && string.IsNullOrWhiteSpace(GroupNameOf(layer))) throw new InvalidDataException($"'{GroupName}' of layer '{layer["key"]}' is not a name.");
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]{0,99}$")]
    private static partial Regex NamePattern();

    public static bool IsName(string value) => NamePattern().IsMatch(value);

    public static bool IsKey(string? value) => value is { Length: <= 100 } && KeyPattern().IsMatch(value);

    public static CanvasSize Preset(string? preset) =>
        preset is not null && Presets.TryGetValue(preset, out var size)
            ? size
            : throw new InvalidDataException($"Unknown canvas preset '{preset}'.");

    // A canvas of its own size: drawn, or a preset only some editions offer, whose key then stands beside the size
    public const int LargestCanvas = 10000;

    public static CanvasSize Canvas(JsonNode? canvas) =>
        canvas is JsonObject size && size.Count == (size.ContainsKey("preset") ? 3 : 2) && (!size.ContainsKey("preset") || IsKey(Text(size, "preset"))) && Pixels(size["width"]) is { } width && Pixels(size["height"]) is { } height
            ? new(width, height)
            : throw new InvalidDataException($"The canvas needs a width and a height from 1 to {LargestCanvas} pixels.");

    private static int? Pixels(JsonNode? node) => node is JsonValue value && value.TryGetValue(out int pixels) && pixels is >= 1 and <= LargestCanvas ? pixels : null;

    public static void Validate(JsonObject document)
    {
        var resources = CheckFrame(document);
        foreach (var layer in Screens(document).SelectMany(screen => screen["layers"]!.AsArray())) CheckLayer(layer, resources);
    }

    // Everything but the layers. The keys of the resources come back for CheckLayer.
    public static HashSet<string> CheckFrame(JsonObject document)
    {
        if (document["pages"] is not JsonArray || document["popups"] is not JsonArray)
            throw new InvalidDataException("Expected pages and popups arrays.");
        // The special screen has the name the program gives it. A program that makes none takes the project's.
        string? special = ProjectSetup.Current.Special?.Name;
        if (document.ContainsKey(Special))
        {
            if (document[Special] is not JsonObject { Count: 3 } own || own["page"] is not JsonObject page ||
                own["layers"] is not JsonArray || own["enabled"]?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
                throw new InvalidDataException($"Expected {Special} with enabled, page and layers.");
            string? called = Text(page, "name");
            if (string.IsNullOrWhiteSpace(called) || (special ??= called) != called) throw new InvalidDataException($"The screen in {Special} is named '{special}'.");
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (special is not null) names.Add(special);
        foreach (var screen in document["pages"]!.AsArray().Concat(document["popups"]!.AsArray()))
        {
            string? name = Text(screen is JsonObject one ? one["page"] : null, "name");
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name))
                throw new InvalidDataException($"Missing or duplicate screen name '{name}'.");
        }

        if (document["resources"] is not JsonArray resources) throw new InvalidDataException("Expected resources array.");
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var files = new HashSet<string>(StringComparer.Ordinal);
        var resourceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var resource in resources)
        {
            if (resource is not JsonObject { Count: 3 } item || !IsKey(Text(item, "key")) || !keys.Add(Text(item, "key")!))
                throw new InvalidDataException("Each resource needs a unique key, file and resourceName.");
            if (Text(item, "file") is not { } file || !FilePattern().IsMatch(file) || !files.Add(file))
                throw new InvalidDataException($"Resource file '{Text(item, "file")}' must be a unique assets/<name>.png.");
            if (Text(item, "resourceName") is not { Length: > 4 and <= 100 } resourceName ||
                !resourceName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                resourceName.Any(c => c is < ' ' or > '~') || !resourceNames.Add(resourceName))
                throw new InvalidDataException($"Resource name '{Text(item, "resourceName")}' must be a unique ASCII .png name.");
        }

        return keys;
    }

    public static HashSet<string> Resources(JsonObject document) =>
        document["resources"]!.AsArray().Select(resource => Text(resource, "key")!).ToHashSet(StringComparer.Ordinal);

    public static void CheckLayer(JsonNode? layer, HashSet<string> resources)
    {
        if (ControlCatalog.Find(layer?["kind"]?.GetValue<string>()) is not { HasStates: true }) return;
        string? key = Text(layer, "key");
        if (layer!["states"] is not JsonObject states || states.Count != Roles.Length || !Roles.All(states.ContainsKey))
            throw new InvalidDataException($"Button '{key}' needs normal, feedback and pressed states.");
        var stateNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var role in Roles)
        {
            var state = states[role] as JsonObject;
            if (Text(state, "name") is not { Length: > 0 } stateName || !stateNames.Add(stateName))
                throw new InvalidDataException($"Button '{key}' needs a unique name for state {role}.");
            if (state!.ContainsKey("image") && !resources.Contains(Text(state, "image") ?? ""))
                throw new InvalidDataException($"Button '{key}' state {role} refers to an unknown resource.");
            // Named styles arrive at stage 06; the reference is kept now so documents need no migration.
            if (state.ContainsKey("style") && !IsKey(Text(state, "style")))
                throw new InvalidDataException($"Button '{key}' state {role} has an invalid style reference.");
        }
    }

    // Pages, popups and the special screen, if there is one; each has page and layers.
    public static List<JsonObject> Screens(JsonObject document) =>
        document["pages"]!.AsArray().Concat(document["popups"]!.AsArray()).Concat(document.ContainsKey(Special) ? [document[Special]] : [])
            .Select(screen => screen as JsonObject ?? throw new InvalidDataException("Expected screen object."))
            .ToList();

    private static string? Text(JsonNode? node, string field) =>
        node?[field] is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;
}

using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// Definitions and their instance overrides are the source of the inherited button properties.
internal sealed class ComponentLibrary
{
    private readonly JsonArray styles;
    private readonly JsonArray components;
    private readonly IReadOnlyDictionary<string, JsonObject> styleByKey;
    private readonly IReadOnlyDictionary<string, JsonObject> componentByKey;
    internal static ComponentLibrary Empty { get; } = new([], []);

    private ComponentLibrary(JsonArray styles, JsonArray components)
    {
        this.styles = styles;
        this.components = components;
        styleByKey = Definitions(styles, "style", "key", "fill");
        foreach (var style in styleByKey.Values) CheckFill(style["fill"]);
        componentByKey = Definitions(components, "component", "key", "kind", "style", "properties");
        foreach (var component in componentByKey.Values)
        {
            if (Text(component["kind"]) != "button" || Text(component["style"]) is not { } style || !styleByKey.ContainsKey(style) ||
                component["properties"] is not JsonObject { Count: 1 } properties || Text(properties["text"]) is null)
                throw Invalid("component definition");
        }
    }

    internal static ComponentLibrary? Read(JsonObject library)
    {
        var styles = Array(library, "styles");
        var components = Array(library, "components");
        return styles.Count == 0 && components.Count == 0 ? null : new ComponentLibrary(styles, components);
    }

    internal void Write(JsonObject library)
    {
        if (styles.Count > 0) library["styles"] = styles.DeepClone();
        if (components.Count > 0) library["components"] = components.DeepClone();
    }

    internal ComponentLibrary AddStyle(string key, string fill)
    {
        if (!DocumentRules.IsKey(key) || styleByKey.ContainsKey(key)) throw new InvalidOperationException($"Invalid or duplicate style key '{key}'.");
        if (!ValidFill(fill)) throw new InvalidOperationException("Enter a color as #RRGGBB or #AARRGGBB.");
        var changed = styles.DeepClone().AsArray();
        changed.Add(new JsonObject { ["key"] = key, ["fill"] = fill });
        return new ComponentLibrary(changed, components);
    }

    internal ComponentLibrary AddButtonComponent(string key, string style, string text)
    {
        if (!DocumentRules.IsKey(key) || componentByKey.ContainsKey(key)) throw new InvalidOperationException($"Invalid or duplicate component key '{key}'.");
        if (!DocumentRules.IsKey(style) || !styleByKey.ContainsKey(style)) throw new InvalidOperationException($"Unknown style '{style}'.");
        if (text is null) throw new InvalidOperationException("A component needs a text value.");
        var changed = components.DeepClone().AsArray();
        changed.Add(new JsonObject
        {
            ["key"] = key, ["kind"] = "button", ["style"] = style,
            ["properties"] = new JsonObject { ["text"] = text }
        });
        return new ComponentLibrary(styles, changed);
    }

    internal ComponentLibrary WithStyleFill(string key, string fill)
    {
        if (!DocumentRules.IsKey(key) || !styleByKey.TryGetValue(key, out var current)) throw new InvalidOperationException($"Unknown style '{key}'.");
        if (!ValidFill(fill)) throw new InvalidOperationException("Enter a color as #RRGGBB or #AARRGGBB.");
        if (Text(current["fill"]) == fill) return this;
        var changed = styles.DeepClone().AsArray();
        changed[styles.IndexOf(current)]!["fill"] = fill;
        return new ComponentLibrary(changed, components);
    }

    internal ComponentLibrary WithComponentText(string key, string text)
    {
        if (!DocumentRules.IsKey(key) || !componentByKey.TryGetValue(key, out var current)) throw new InvalidOperationException($"Unknown component '{key}'.");
        if (text is null) throw new InvalidOperationException("A component needs a text value.");
        if (Text(current["properties"]!["text"]) == text) return this;
        var changed = components.DeepClone().AsArray();
        changed[components.IndexOf(current)]!["properties"]!["text"] = text;
        return new ComponentLibrary(styles, changed);
    }

    internal bool SameAs(ComponentLibrary? other) => ReferenceEquals(this, other) || other is not null &&
        JsonNode.DeepEquals(styles, other.styles) && JsonNode.DeepEquals(components, other.components);

    internal bool Contains(string key) => componentByKey.ContainsKey(key);

    // Input states may carry the name, text color, alignment and other local fields. Text and fill belong to the overrides alone.
    internal void ReadInstance(JsonObject layer)
    {
        if (layer.ContainsKey("kind") && Text(layer["kind"]) != "button") throw Invalid("component kind");
        if (layer.ContainsKey("states"))
        {
            if (layer["states"] is not JsonObject states) throw Invalid("component states");
            foreach (var (role, value) in states)
                if (!DocumentRules.Roles.Contains(role) || value is not JsonObject state || state.ContainsKey("text") || state.ContainsKey("fill"))
                    throw Invalid("component states");
        }
        Resolve(layer);
    }

    internal void Resolve(JsonObject layer)
    {
        if (!layer.ContainsKey("component"))
        {
            if (layer.ContainsKey("overrides")) throw Invalid("component overrides");
            return;
        }
        var effective = Effective(layer);
        layer["kind"] = "button";
        if (!layer.ContainsKey("name")) layer["name"] = Text(layer["key"]) ?? throw Invalid("component instance key");
        if (!layer.ContainsKey("font")) layer["font"] = effective["font"]!.DeepClone();
        if (!layer.ContainsKey("states")) layer["states"] = new JsonObject();
        if (layer["states"] is not JsonObject states || states.Any(one => !DocumentRules.Roles.Contains(one.Key)))
            throw Invalid("component states");
        foreach (var role in DocumentRules.Roles)
        {
            var inherited = effective["states"]![role]!.AsObject();
            if (!states.ContainsKey(role)) states[role] = new JsonObject();
            if (states[role] is not JsonObject state) throw Invalid("component state");
            foreach (var (field, value) in inherited)
                if (field is "text" or "fill" || !state.ContainsKey(field)) state[field] = value?.DeepClone();
        }
    }

    internal void WriteInstance(JsonObject layer)
    {
        var effective = Effective(layer);
        layer.Remove("kind");
        if (Text(layer["name"]) == Text(layer["key"])) layer.Remove("name");
        if (JsonNode.DeepEquals(layer["font"], effective["font"])) layer.Remove("font");
        if (layer["states"] is not JsonObject states) throw Invalid("component states");
        foreach (var role in DocumentRules.Roles)
        {
            var state = states[role] as JsonObject ?? throw Invalid("component state");
            var inherited = effective["states"]![role]!.AsObject();
            foreach (var (field, value) in inherited)
            {
                if (JsonNode.DeepEquals(state[field], value)) state.Remove(field);
                else if (field is "text" or "fill") throw Invalid("component state override");
            }
            if (state.Count == 0) states.Remove(role);
        }
        if (states.Count == 0) layer.Remove("states");
    }

    private JsonObject Effective(JsonObject layer)
    {
        if (Text(layer["component"]) is not { } key || !componentByKey.TryGetValue(key, out var component))
            throw Invalid("component reference");
        var overrides = new JsonObject();
        if (layer.TryGetPropertyValue("overrides", out var node))
        {
            overrides = node as JsonObject ?? throw Invalid("component overrides");
            CheckOverrides(overrides, true);
        }
        string text = Text(component["properties"]!["text"])!;
        string fill = Text(styleByKey[Text(component["style"])!]["fill"])!;
        var effective = new JsonObject();
        ControlCatalog.Get("button").Fill(effective, text, null);
        foreach (string role in DocumentRules.Roles)
        {
            var local = overrides["states"]?[role];
            effective["states"]![role]!["text"] = Text(local?["text"]) ?? Text(overrides["text"]) ?? text;
            effective["states"]![role]!["fill"] = Text(local?["fill"]) ?? Text(overrides["fill"]) ?? fill;
        }
        return effective;
    }

    private static void CheckOverrides(JsonObject overrides, bool allowStates)
    {
        foreach (var (field, value) in overrides)
            switch (field)
            {
                case "text" when Text(value) is not null: break;
                case "fill": CheckFill(value); break;
                case "states" when allowStates && value is JsonObject states:
                    foreach (var (role, local) in states)
                    {
                        if (!DocumentRules.Roles.Contains(role) || local is not JsonObject fields) throw Invalid("state overrides");
                        CheckOverrides(fields, false);
                    }
                    break;
                default: throw Invalid("component override");
            }
    }

    private static JsonArray Array(JsonObject library, string field)
    {
        if (!library.TryGetPropertyValue(field, out var value) || value is JsonObject { Count: 0 }) return [];
        return value is JsonArray items ? items.DeepClone().AsArray() : throw Invalid(field);
    }

    private static Dictionary<string, JsonObject> Definitions(JsonArray array, string field, params string[] fields)
    {
        var definitions = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var node in array)
        {
            if (node is not JsonObject one || one.Count != fields.Length || !fields.All(one.ContainsKey) ||
                Text(one["key"]) is not { } key || !DocumentRules.IsKey(key) || !definitions.TryAdd(key, one))
                throw Invalid(field);
        }
        return definitions;
    }

    private static void CheckFill(JsonNode? node)
    {
        if (Text(node) is not { } fill || !ValidFill(fill)) throw Invalid("component fill");
    }

    internal static bool ValidFill(string? fill) => fill is { Length: 7 or 9 } && fill[0] == '#' && fill[1..].All(Uri.IsHexDigit);
    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    private static InvalidDataException Invalid(string field) => new($"Invalid or unsupported {field} in version 5 project.");
}

using System.Text.Json.Nodes;

namespace Editor.Core.Model;

public sealed partial class Document
{
    // Older documents can contain an unrelated, opaque field named "component".
    public bool IsComponentInstance(JsonObject layer) => Library5 is not null && layer.ContainsKey("component");

    private ComponentLibrary Components => Project5 is null
        ? throw new InvalidOperationException("Components require a version 5 project.")
        : Library5 ?? ComponentLibrary.Empty;

    public Document AddStyle(string key, string fill) => WithLibrary(Components.AddStyle(key, fill), false);

    public Document AddButtonComponent(string key, string style, string text) =>
        WithLibrary(Components.AddButtonComponent(key, style, text), false);

    public LayerCopy AddInstance(string screenKey, string component, PixelRect rect)
    {
        if (!Components.Contains(component)) throw new InvalidOperationException($"Unknown component '{component}'.");
        // Reuse the same key, number and stacking rules as inserting an ordinary button.
        var added = AddLayer(screenKey, "button", rect);
        var draft = new Draft(added.Document);
        var (screen, index) = FindLayer(draft.Screens, added.Key);
        var instance = screen.Edit(index);
        instance["component"] = component;
        Components.Resolve(instance);
        return new(new Document(draft), added.Key);
    }

    public Document WithStyleFill(string key, string fill) => WithLibrary(Components.WithStyleFill(key, fill), true);

    public Document WithComponentText(string key, string text) =>
        WithLibrary(Components.WithComponentText(key, text), true);

    private Document WithLibrary(ComponentLibrary library, bool refresh)
    {
        if (ReferenceEquals(library, Library5)) return this;
        var draft = new Draft(this);
        if (refresh)
        {
            foreach (var screen in draft.Screens)
                for (int i = 0; i < screen.Layers.Count; i++)
                    if (screen.Layers[i].ContainsKey("component")) library.Resolve(screen.Edit(i));
        }
        return new Document(draft) { Project5 = Project5! with { Library = library } };
    }

    // Null restores inheritance. A local empty label deliberately hides the template's text.
    public Document WithInstanceText(string layerKey, string? text) => WithOverride(layerKey, "text", text);
    public Document WithInstanceFill(string layerKey, string? fill) => WithOverride(layerKey, "fill", fill);

    private Document WithOverride(string layerKey, string field, string? value)
    {
        var draft = new Draft(this);
        var (screen, index) = FindLayer(draft.Screens, layerKey);
        if (Library5 is null || !screen.Layers[index].ContainsKey("component"))
            throw new InvalidOperationException($"Layer '{layerKey}' is not a component instance.");
        if (field == "fill" && value is not null && !ComponentLibrary.ValidFill(value))
            throw new InvalidOperationException("Enter a color as #RRGGBB or #AARRGGBB.");
        var layer = screen.Edit(index);
        var overrides = layer["overrides"] as JsonObject;
        if (value is not null) SetInstanceStateOverride(layer, "normal", field, JsonValue.Create(value), shared: true);
        else if (overrides is not null)
        {
            overrides.Remove(field);
            if (overrides["states"] is JsonObject states && states["normal"] is JsonObject normal)
            {
                normal.Remove(field);
                if (normal.Count == 0) states.Remove("normal");
                if (states.Count == 0) overrides.Remove("states");
            }
            if (overrides.Count == 0) layer.Remove("overrides");
        }
        Library5.Resolve(layer);
        return new Document(draft);
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;
using Editor.Core.Model;

namespace Editor.Windows;

public sealed record EditionLinks(string Site, string Repository, string Issues, string License);

// A canvas size one edition offers besides the general ones of the core. A project made with it keeps the size itself, not
// the key, so that every other edition opens it.
public sealed record EditionPreset(string Key, string Label, int Width, int Height)
{
    [JsonIgnore] public CanvasSize Size => new(Width, Height);
}

// What makes the common editor one product: editions/<Edition>/edition.json, chosen by the build (docs/editions.ru.md).
// The core and the canvas do not know it.
public sealed record Product(string Name, string? Channel, string Executable, string AppId, string DataFolder,
    EditionLinks Links, IReadOnlyList<EditionPreset> Presets, IReadOnlyList<string> Integrations)
{
    // Exporters and importers of a vendor's format, by name. None is written yet.
    private static readonly string[] Known = [];

    private static readonly JsonSerializerOptions Strict = new(JsonSerializerOptions.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true
    };

    public static Product Read(string json)
    {
        var product = JsonSerializer.Deserialize<Product>(json, Strict) ?? throw new JsonException("An edition needs a description.");
        foreach (string text in new[] { product.Name, product.Executable, product.AppId, product.DataFolder }) ArgumentException.ThrowIfNullOrWhiteSpace(text);
        foreach (string link in new[] { product.Links.Site, product.Links.Repository, product.Links.Issues, product.Links.License })
            if (!link.StartsWith("https://", StringComparison.Ordinal)) throw new JsonException($"'{link}' is not a link.");
        foreach (var preset in product.Presets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(preset.Key);
            ArgumentException.ThrowIfNullOrWhiteSpace(preset.Label);
            if (Document.Presets.ContainsKey(preset.Key) || product.Presets.Count(other => other.Key == preset.Key || other.Size == preset.Size) > 1)
                throw new JsonException($"The canvas preset '{preset.Key}' needs a key and a size of its own.");
            Document.Create(preset.Size, preset.Label);  // refuses a size no canvas can have
        }
        if (product.Integrations.Except(Known).FirstOrDefault() is { } unknown) throw new JsonException($"Unknown integration '{unknown}'.");
        return product;
    }
}

public static class Edition
{
    // Set by the tests alone, to look at an edition that is not built
    public static Product Current { get; internal set; } = Load();

    public static string Name => Current.Channel is { } channel ? $"{Current.Name} · {channel}" : Current.Name;

    // The general sizes first, then the edition's own
    public static IEnumerable<(string Key, CanvasSize Size)> Presets =>
        [.. Document.Presets.Select(preset => (preset.Key, preset.Value)), .. Current.Presets.Select(preset => (preset.Key, preset.Size))];

    public static string PresetName(string key) => Own(key)?.Label ?? Loc.T("Preset." + key);
    public static EditionPreset? Own(string key) => Current.Presets.FirstOrDefault(preset => preset.Key == key);

    // The preset a project has: a general one by its key, the edition's own by its size
    public static string? PresetOf(Document document) =>
        document.Preset ?? Current.Presets.FirstOrDefault(preset => preset.Size == document.Size)?.Key;

    private static Product Load()
    {
        using var file = new System.IO.StreamReader(typeof(Edition).Assembly.GetManifestResourceStream("edition.json")!);
        return Product.Read(file.ReadToEnd());
    }
}

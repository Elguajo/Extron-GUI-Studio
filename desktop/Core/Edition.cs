using Editor.Core.Model;
using System.Reflection;
using System.Text.Json;

namespace Editor.Core;

// Product configuration is embedded at build time. All editions retain the built-in
// document presets so the examples can be opened independently of the host.
public static class Edition
{
    private sealed record Preset(string Key, string Label, int Width, int Height);
    private sealed record Product(string Name, Preset[] Presets);

    private static readonly Dictionary<string, string> Labels = new(StringComparer.Ordinal);
    public static string Name { get; }
    public static IReadOnlyDictionary<string, CanvasSize> Sizes { get; }
    public static string PresetName(string key) => Labels[key];

    static Edition()
    {
        using var data = typeof(Edition).Assembly.GetManifestResourceStream("edition.json")!;
        var id = typeof(Edition).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "Edition").Value!;
        using var catalog = JsonDocument.Parse(data);
        if (!catalog.RootElement.TryGetProperty(id, out var profile))
            throw new InvalidDataException($"Unknown edition {id}");
        var product = profile.Deserialize<Product>(JsonSerializerOptions.Web)
            ?? throw new InvalidDataException("Missing product description.");
        ArgumentException.ThrowIfNullOrWhiteSpace(product.Name);
        Name = product.Name;
        var sizes = new Dictionary<string, CanvasSize>(StringComparer.Ordinal);
        void Add(Preset preset)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(preset.Key);
            ArgumentException.ThrowIfNullOrWhiteSpace(preset.Label);
            if (preset.Width is < 1 or > DocumentRules.LargestCanvas ||
                preset.Height is < 1 or > DocumentRules.LargestCanvas)
                throw new InvalidDataException($"Invalid canvas size for {preset.Key}");
            sizes.Add(preset.Key, new(preset.Width, preset.Height));
            Labels.Add(preset.Key, preset.Label);
        }

        Add(new("landscape", "Landscape", 1280, 800));
        Add(new("portrait", "Portrait", 320, 480));
        Add(new("wide", "Full HD", 1920, 1080));
        Add(new("tablet", "Tablet", 1024, 768));
        foreach (var preset in product.Presets) Add(preset);
        Sizes = sizes.AsReadOnly();
    }
}

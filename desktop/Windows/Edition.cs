using System.Text.Json;
using Editor.Core.Model;

namespace Editor.Windows;

public static class Edition
{
    // Set by the tests alone, to look at an edition that is not built
    public static Product Current
    {
        get => current;
        internal set => ProjectSetup.Current = (current = Known(value)).Setup;
    }

    private static Product current = Load();

    public static string Name => Current.Channel is { } channel ? $"{Current.Name} · {channel}" : Current.Name;

    public static IEnumerable<(string Key, CanvasSize Size)> Presets => Document.Presets.Select(preset => (preset.Key, preset.Value));

    public static string PresetName(string key) => Own(key)?.Label ?? Loc.T("Preset." + key);
    private static EditionPreset? Own(string key) => Current.Presets.FirstOrDefault(preset => preset.Key == key);

    // The preset a project has. One of another edition has no name here: only its size is known.
    public static string? PresetOf(Document document) => document.Preset is { } key && (Own(key) is not null || Loc.Complete("Preset." + key)) ? key : null;

    private static Product Load()
    {
        var product = Known(Product.Of(typeof(Edition).Assembly));
        ProjectSetup.Current = product.Setup;
        return product;
    }

    private static Product Known(Product product) =>
        product.Integrations.FirstOrDefault(name => !Integration.All.ContainsKey(name)) is { } unknown ? throw new JsonException($"Unknown integration '{unknown}'.") : product;
}

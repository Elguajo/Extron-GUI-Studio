using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Editor.Core.Model;

namespace Editor;

public sealed record EditionLinks(string Site, string Repository, string Issues, string License);

// A canvas size one edition offers besides the general ones of the core. A project keeps the size with the key, so that
// every other edition opens it.
public sealed record EditionPreset(string Key, string Label, int Width, int Height)
{
    [JsonIgnore] public CanvasSize Size => new(Width, Height);
}

// What makes the common editor one product: editions/<Edition>/edition.json, chosen by the build (docs/editions.ru.md).
// The core and the canvas do not know it. The MCP server reads the same file.
public sealed record Product(string Name, string? Channel, string Executable, string? AppId, string DataFolder,
    EditionLinks Links, IReadOnlyList<EditionPreset> Presets, IReadOnlyList<string> Integrations)
{
    // The ending of the project files it makes. All endings of the family are opened.
    public string Extension { get; init; } = ".jilo";
    // Whether the sizes of the core are offered too
    public bool GeneralPresets { get; init; } = true;
    // The numbers every new element gets for a device maker's format
    public IReadOnlyList<NumberRule> Numbers { get; init; } = [];
    // The screen its maker's device shows by itself, if it has one
    public SpecialScreen? SpecialScreen { get; init; }
    // The looks of the program's icon a person may choose from, icons/<name>.ico. The first one is app.ico.
    public IReadOnlyList<string> Icons { get; init; } = [];

    private static readonly JsonSerializerOptions Strict = new(JsonSerializerOptions.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true
    };

    public static Product Read(string json)
    {
        var product = JsonSerializer.Deserialize<Product>(json, Strict) ?? throw new JsonException("An edition needs a description.");
        foreach (string text in new[] { product.Name, product.Executable, product.DataFolder, product.AppId ?? product.Name }) ArgumentException.ThrowIfNullOrWhiteSpace(text);
        foreach (string link in new[] { product.Links.Site, product.Links.Repository, product.Links.Issues, product.Links.License })
            if (!link.StartsWith("https://", StringComparison.Ordinal)) throw new JsonException($"'{link}' is not a link.");
        if (!ProjectFile.IsProject("a" + product.Extension)) throw new JsonException($"The editor opens no '{product.Extension}' files.");
        foreach (var preset in product.Presets)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(preset.Label);
            if (!Document.IsOwnPreset(preset.Key) || product.Presets.Count(other => other.Key == preset.Key) > 1)
                throw new JsonException($"The canvas preset '{preset.Key}' needs a key of its own.");
            Document.Create(preset.Size, preset.Label);  // refuses a size no canvas can have
        }
        if (product.Presets.Count == 0 && !product.GeneralPresets) throw new JsonException("An edition offers a canvas preset.");
        foreach (var number in product.Numbers)
            if (!product.Integrations.Contains(number.Integration) || string.IsNullOrWhiteSpace(number.Name) || string.IsNullOrWhiteSpace(number.Label) || number.Kinds.Count == 0)
                throw new JsonException($"The number '{number.Name}' belongs to an integration of the edition and has a label and kinds.");
        if (product.SpecialScreen is { } special && (special.Id is not [>= 'A' and <= 'Z', ..] || !special.Id.All(char.IsAsciiLetter) || string.IsNullOrWhiteSpace(special.Name) || string.IsNullOrWhiteSpace(special.Meaning)))
            throw new JsonException("The special screen has an id of letters, a name and a meaning.");
        return product;
    }

    public static Product Of(System.Reflection.Assembly assembly)
    {
        using var file = new StreamReader(assembly.GetManifestResourceStream("edition.json")!);
        return Read(file.ReadToEnd());
    }

    // What its new projects are made with
    [JsonIgnore]
    public ProjectSetup Setup => new()
    {
        Extension = Extension, Numbers = Numbers, Special = SpecialScreen,
        Presets = (GeneralPresets ? new ProjectSetup().Presets : new Dictionary<string, CanvasSize>())
            .Concat(Presets.Select(preset => KeyValuePair.Create(preset.Key, preset.Size))).ToDictionary(StringComparer.Ordinal)
    };
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExtronStudio.Gdl.Generation;

/// <summary>Input of the Home generator: the format of studio/extron/home.json.</summary>
public sealed record HomeSpec
{
    public required string Profile { get; init; }
    public required string Name { get; init; }
    public required PageSpec Page { get; init; }
    public required IReadOnlyList<LayerSpec> Layers { get; init; }

    static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Skip,
        RespectRequiredConstructorParameters = true,
    };

    public static HomeSpec Parse(string json) =>
        JsonSerializer.Deserialize<HomeSpec>(json, Options) ?? throw new JsonException("empty Home specification");

    public static HomeSpec Load(string path) => Parse(File.ReadAllText(path));
}

public sealed record PageSpec
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required int ObjectId { get; init; }
    public string? Background { get; init; }
}

public sealed record LayerSpec
{
    public required string Key { get; init; }
    /// <summary>shape, label, button or slider.</summary>
    public required string Kind { get; init; }
    public required string Name { get; init; }
    public required int ObjectId { get; init; }
    public int? ControlId { get; init; }
    /// <summary>left, top, width, height.</summary>
    public required int[] Rect { get; init; }
    public string? Text { get; init; }
    public string? TextColor { get; init; }
    public string? Background { get; init; }
    public string? FillColor { get; init; }
    public FontSpec? Font { get; init; }
    public IReadOnlyDictionary<string, StateSpec>? States { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
    public NativeSpec? Native { get; init; }
}

public sealed record FontSpec
{
    public string? Family { get; init; }
    public double? Size { get; init; }
    public bool Bold { get; init; }
}

public sealed record StateSpec
{
    public required string Name { get; init; }
    public required string Text { get; init; }
    public required string Fill { get; init; }
    public required string TextColor { get; init; }
}

public sealed record NativeSpec
{
    public double? Radius { get; init; }
    public string? TrackColor { get; init; }
    public double? TrackWidth { get; init; }
    public string? ThumbColor { get; init; }
    public double? ThumbWidth { get; init; }
    public double? ThumbHeight { get; init; }
}

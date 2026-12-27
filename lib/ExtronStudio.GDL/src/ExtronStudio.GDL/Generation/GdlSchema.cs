using System.Text.Json;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Generation;

/// <summary>Class layout of one GUI Designer type: full name, library and members in serialization order.</summary>
public sealed class SchemaType
{
    public required string Key { get; init; }
    public required ClassMetadata Metadata { get; init; }
}

/// <summary>
/// Class and member layout of GUI Designer 1.28.0.7 types used by generated projects.
/// The schema holds only names and member types; it contains no project data.
/// </summary>
public sealed class GdlSchema
{
    public required IReadOnlyList<NrbfLibrary> Libraries { get; init; }
    public required IReadOnlyDictionary<string, SchemaType> Types { get; init; }

    static readonly Lazy<GdlSchema> Embedded = new(() =>
    {
        using var stream = typeof(GdlSchema).Assembly.GetManifestResourceStream("ExtronStudio.Gdl.Schema.types.json")
            ?? throw new InvalidOperationException("embedded schema is missing");
        return Parse(stream);
    });

    /// <summary>The schema for GUI Designer 1.28.0.7 shipped with the library.</summary>
    public static GdlSchema GuiDesigner1280 => Embedded.Value;

    public SchemaType this[string key] =>
        Types.TryGetValue(key, out var t) ? t : throw new KeyNotFoundException($"schema has no type {key}");

    public static GdlSchema Parse(Stream json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var libraries = root.GetProperty("libraries").EnumerateObject()
            .Select(p => new NrbfLibrary { Id = int.Parse(p.Name, System.Globalization.CultureInfo.InvariantCulture), Name = p.Value.GetString()! })
            .ToList();
        var types = new Dictionary<string, SchemaType>(StringComparer.Ordinal);
        foreach (var t in root.GetProperty("types").EnumerateObject())
        {
            var name = t.Value[0].GetString()!;
            int? library = t.Value[1].ValueKind == JsonValueKind.Null ? null : t.Value[1].GetInt32();
            var names = new List<string>();
            var memberTypes = new List<MemberType>();
            foreach (var m in t.Value[2].EnumerateObject())
            {
                names.Add(m.Name);
                var kind = (BinaryType)m.Value[0].GetInt32();
                var info = m.Value[1];
                memberTypes.Add(kind switch
                {
                    BinaryType.Primitive or BinaryType.PrimitiveArray => new MemberType(kind, (PrimitiveType)info.GetInt32()),
                    BinaryType.SystemClass => MemberType.SystemClass(info.GetString()!),
                    BinaryType.Class => MemberType.Class(info[0].GetString()!, info[1].GetInt32()),
                    _ => new MemberType(kind),
                });
            }
            types[t.Name] = new SchemaType
            {
                Key = t.Name,
                Metadata = new ClassMetadata { Name = name, MemberNames = names, MemberTypes = memberTypes, LibraryId = library },
            };
        }
        return new GdlSchema { Libraries = libraries, Types = types };
    }
}

using System.Globalization;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Generation;

/// <summary>
/// Builds an NRBF graph of GUI Designer objects from the schema.
/// Members that are not given get the defaults GUI Designer accepts: 0 for primitives, a zero-valued wrapper
/// for enum-like value types, null for references. Each string value becomes its own string record.
/// Ids: the project root is 1; other objects get 6, 7, … in creation order, negative for inline value types.
/// </summary>
public sealed class GraphBuilder
{
    public const string ProjectKey = "PBProject";

    readonly GdlSchema schema;
    readonly List<NrbfRecord> records = [];
    readonly Dictionary<string, (ClassMetadata Metadata, int Id)> metadata = new(StringComparer.Ordinal);
    int nextId = 5;

    public GraphBuilder(GdlSchema? schema = null)
    {
        this.schema = schema ?? GdlSchema.GuiDesigner1280;
        foreach (var lib in this.schema.Libraries)
            records.Add(new NrbfLibrary { Id = lib.Id, Name = lib.Name });
    }

    int Alloc() => ++nextId;

    /// <summary>Creates a top-level object and returns a reference to it.</summary>
    public NrbfReference Obj(string key, params (string Member, object? Value)[] values) =>
        (NrbfReference)Create(key, inline: false, ToDictionary(values));

    public NrbfReference Obj(string key, IReadOnlyDictionary<string, object?> values) =>
        (NrbfReference)Create(key, inline: false, values);

    /// <summary>Creates a value type written inline in its owner (System.Drawing.Color, Size, enum wrappers).</summary>
    public NrbfClass Inline(string key, params (string Member, object? Value)[] values) =>
        (NrbfClass)Create(key, inline: true, ToDictionary(values));

    /// <summary>A List&lt;Extron.GUICPro.<paramref name="key"/>&gt; with its backing array.</summary>
    public NrbfReference Items(string key, IReadOnlyList<NrbfRecord>? items = null)
    {
        items ??= [];
        int id = Alloc();
        records.Add(new NrbfArray
        {
            Id = id, Kind = RecordType.BinaryArray, ArrayType = BinaryArrayType.Single, Lengths = [items.Count],
            ElementType = MemberType.Class("Extron.GUICPro." + key, 2), Items = [.. items],
        });
        return Obj("List:" + key, ("_items", new NrbfReference(id)), ("_size", items.Count), ("_version", items.Count));
    }

    /// <summary>The finished document. The project root must have been created.</summary>
    public NrbfDocument Build()
    {
        if (!metadata.ContainsKey(ProjectKey)) throw new InvalidOperationException("the project root was not created");
        var doc = new NrbfDocument { Header = new NrbfHeader(1) };
        doc.Records.AddRange(records);
        return doc;
    }

    static Dictionary<string, object?> ToDictionary((string Member, object? Value)[] values)
    {
        var d = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (m, v) in values) d[m] = v;
        return d;
    }

    NrbfRecord Create(string key, bool inline, IReadOnlyDictionary<string, object?> values)
    {
        var type = schema[key];
        var meta = type.Metadata;
        var unknown = values.Keys.Where(k => meta.IndexOf(k) < 0).ToList();
        if (unknown.Count > 0) throw new ArgumentException($"{key} has no members {string.Join(", ", unknown)}");

        int id = key == ProjectKey ? 1 : Alloc() * (inline ? -1 : 1);
        if (!metadata.TryGetValue(key, out var defined)) metadata[key] = defined = (meta, id);
        var kind = defined.Id != id ? RecordType.ClassWithId
            : meta.LibraryId is not null ? RecordType.ClassWithMembersAndTypes : RecordType.SystemClassWithMembersAndTypes;
        var slots = new NrbfValue[meta.MemberNames.Count];
        var record = new NrbfClass { Id = id, Kind = kind, MetadataId = defined.Id, Metadata = defined.Metadata, Values = slots };
        if (!inline) records.Add(record);

        var types = meta.MemberTypes!;
        for (int i = 0; i < slots.Length; i++)
        {
            values.TryGetValue(meta.MemberNames[i], out var value);
            var t = types[i];
            if (t.Kind == BinaryType.Primitive)
                slots[i] = new NrbfPrimitive(t.Primitive, Convert(t.Primitive, value ?? 0));
            else if (t.Kind == BinaryType.Class && IsEnumLike(t.ClassName!))
                slots[i] = Create(ShortName(t.ClassName!), inline: true, new Dictionary<string, object?> { ["value__"] = value ?? 0 });
            else
                slots[i] = value switch
                {
                    null => new NrbfNull(),
                    string s => new NrbfString { Id = Alloc(), Value = s },
                    NrbfRecord r => r,
                    _ => throw new ArgumentException($"{key}.{meta.MemberNames[i]}: {value} is not valid for {t.Kind}"),
                };
        }
        return inline ? record : new NrbfReference(id);
    }

    static string ShortName(string className) => className[(className.LastIndexOf('.') + 1)..];

    static bool IsEnumLike(string className)
    {
        var s = ShortName(className);
        return s.EndsWith("Enum", StringComparison.Ordinal) || s.EndsWith("SliderBitmap", StringComparison.Ordinal)
            || s.EndsWith("CreateWidgetFlag", StringComparison.Ordinal);
    }

    static object Convert(PrimitiveType p, object v)
    {
        var c = CultureInfo.InvariantCulture;
        return p switch
        {
            PrimitiveType.Boolean => v is bool b ? b : System.Convert.ToDouble(v, c) != 0,
            PrimitiveType.Byte => System.Convert.ToByte(v, c),
            PrimitiveType.SByte => System.Convert.ToSByte(v, c),
            PrimitiveType.Int16 => System.Convert.ToInt16(v, c),
            PrimitiveType.UInt16 => System.Convert.ToUInt16(v, c),
            PrimitiveType.Int32 => System.Convert.ToInt32(v, c),
            PrimitiveType.UInt32 => System.Convert.ToUInt32(v, c),
            PrimitiveType.Int64 or PrimitiveType.TimeSpan => System.Convert.ToInt64(v, c),
            PrimitiveType.UInt64 or PrimitiveType.DateTime => System.Convert.ToUInt64(v, c),
            PrimitiveType.Single => System.Convert.ToSingle(v, c),
            PrimitiveType.Double => System.Convert.ToDouble(v, c),
            PrimitiveType.Char or PrimitiveType.Decimal => System.Convert.ToString(v, c)!,
            _ => throw new ArgumentException($"unsupported primitive {p}"),
        };
    }
}

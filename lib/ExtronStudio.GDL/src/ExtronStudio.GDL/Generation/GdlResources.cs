using System.Buffers.Binary;
using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Generation;

/// <summary>A resource of the project's ResourceSet and how many references name it.</summary>
public sealed record GdlResourceInfo(string Class, int Type, string Name, int Size, long DataLength, bool IsDefault, int Author, int References);

/// <summary>
/// The project's ResourceSet (phase 4, RESOURCE_SYSTEM.ru.md): list resources, add own images, fonts and borders,
/// remove resources nothing refers to. Resource types: 2 image, 6 border, 7 font. A reference matches a resource
/// by name and type. Images are PNG bytes inside System.Drawing.Bitmap; fonts are one TrueType file.
/// </summary>
public static class GdlResources
{
    public const int ImageType = 2, BorderType = 6, FontType = 7;

    /// <summary>GUI Designer names a font resource "&lt;family&gt; Regular Bold Italic" and references it by that name (E-011).</summary>
    public static string FontResourceName(string family) => family + " Regular Bold Italic";

    public static IReadOnlyList<GdlResourceInfo> List(NrbfDocument doc)
    {
        var references = References(doc);
        var result = new List<GdlResourceInfo>();
        foreach (var res in Resources(doc))
        {
            string name = doc.String(res["PBResource+nameField"]) ?? "";
            int type = EnumValue(doc, res["PBResource+typeField"]);
            long data = doc.Resolve(res["PBResource+dataField"]) switch
            {
                NrbfArray a => a.PrimitiveData?.Length ?? a.TotalLength,
                NrbfClass c when c.Has("Data") && doc.Array(c["Data"]) is { } d => d.PrimitiveData?.Length ?? d.TotalLength,
                _ => 0,
            };
            result.Add(new GdlResourceInfo(res.Metadata.ShortName, type, name, (int)((NrbfPrimitive)doc.Resolve(res["PBResource+sizeField"])).Value,
                data, doc.Resolve(res["PBResource+mIsDefault"]) is NrbfPrimitive { Value: true }, EnumValue(doc, res["PBResource+authorField"]),
                references.GetValueOrDefault((name, type))));
        }
        return result;
    }

    /// <summary>Adds a PNG image resource. The name must be new; GUI Designer keeps the PNG bytes as they are.</summary>
    public static void AddImage(NrbfDocument doc, string name, byte[] png, string? fileName = null)
    {
        var (width, height, bitDepth) = PngInfo(png);
        RequireNew(doc, name, ImageType);
        var g = GraphBuilder.Extend(doc);
        var bitmap = g.Obj("Bitmap", ("Data", g.Bytes(png)));
        var resource = g.Obj("PBImageResource",
            ("widthField", width), ("heightField", height), ("horizontalResolutionField", 96), ("verticalResolutionField", 96),
            ("bitDepthField", bitDepth), ("frameCountField", 1),
            ("PBResource+nameField", name), ("PBResource+typeField", ImageType), ("PBResource+languageField", "en-US"),
            ("PBResource+filenameField", fileName), ("PBResource+sizeField", png.Length), ("PBResource+authorField", 1),
            ("PBResource+dataField", bitmap));
        Append(doc, g, resource);
    }

    /// <summary>
    /// Adds a TrueType font resource for <paramref name="family"/> under the name GUI Designer uses
    /// (<see cref="FontResourceName"/>). Only fonts whose licence allows embedding may be added (OFL and similar).
    /// </summary>
    public static void AddFont(NrbfDocument doc, string family, byte[] ttf, string fileName) =>
        AddFont(doc, new GdlFont(family, ttf, fileName));

    /// <inheritdoc cref="AddFont(NrbfDocument, string, byte[], string)"/>
    public static void AddFont(NrbfDocument doc, GdlFont font)
    {
        RequireNew(doc, font.ResourceName, FontType);
        var g = GraphBuilder.Extend(doc);
        Append(doc, g, FontResource(g, font));
    }

    /// <summary>The PBFontResource record, as GUI Designer writes one for a user font (E-025).</summary>
    internal static NrbfReference FontResource(GraphBuilder g, GdlFont font) => g.Obj("PBFontResource",
        ("familyNameField", g.Strings([font.Family])), ("styleNameField", g.Strings(["Regular Bold Italic"])),
        ("windowsFamilyNameField", font.Family), ("windowsStyleNameField", "Regular"),
        ("PBResource+nameField", font.ResourceName), ("PBResource+typeField", FontType), ("PBResource+languageField", "en-US"),
        ("PBResource+filenameField", font.FileName), ("PBResource+sizeField", font.Data.Length), ("PBResource+authorField", 1),
        ("PBResource+dataField", g.Bytes(font.Data)));

    /// <summary>Adds a border resource (shape 1 = rectangle, style 0 = flat), as the generator writes for Home.</summary>
    public static void AddBorder(NrbfDocument doc, string name, int cornerRadius, int thickness, int depth = 0)
    {
        RequireNew(doc, name, BorderType);
        var g = GraphBuilder.Extend(doc);
        var data = g.Obj("PBBorderInfo", ("typeField", 1), ("styleField", 0), ("cornerRadiusField", cornerRadius),
            ("thicknessField", thickness), ("depthField", depth), ("lightAngleField", 362.0f), ("lightBrightnessField", 1.75f));
        var resource = g.Obj("PBBorderResource", ("PBResource+nameField", name), ("PBResource+languageField", "en-US"),
            ("PBResource+dataField", data), ("PBResource+typeField", BorderType), ("PBResource+sizeField", 474));
        Append(doc, g, resource);
    }

    /// <summary>
    /// Removes every resource for which <paramref name="remove"/> is true and nothing refers to it, then drops the
    /// records only those resources used (<see cref="NrbfCompactor"/>). Returns the names removed.
    /// </summary>
    public static IReadOnlyList<string> RemoveUnused(NrbfDocument doc, Func<GdlResourceInfo, bool>? remove = null)
    {
        var infos = List(doc);
        var list = ResourceList(doc);
        var array = doc.Array(list["_items"]) ?? throw new GdlFormatException("resource list has no items");
        int size = (int)((NrbfPrimitive)list["_size"]).Value;
        var kept = new List<NrbfRecord>();
        var removed = new List<string>();
        int index = 0;
        foreach (var item in array.Items!.Take(size))
        {
            if (doc.Resolve(item) is not NrbfClass) { kept.Add(item); continue; }
            var info = infos[index++];
            if (info.References == 0 && (remove?.Invoke(info) ?? true)) removed.Add(info.Name);
            else kept.Add(item);
        }
        if (removed.Count == 0) return removed;
        array.Items = kept;
        array.Lengths = [kept.Count];
        list["_size"] = new NrbfPrimitive(PrimitiveType.Int32, kept.Count);
        doc.Reindex();
        NrbfCompactor.RemoveUnreachable(doc);
        return removed;
    }

    /// <summary>Counts PBResourceReference* objects by (name, type).</summary>
    public static Dictionary<(string Name, int Type), int> References(NrbfDocument doc)
    {
        var result = new Dictionary<(string, int), int>();
        foreach (var r in doc.Walk().OfType<NrbfClass>().Where(c => c.Metadata.ShortName.StartsWith("PBResourceReference", StringComparison.Ordinal)))
        {
            var key = (doc.String(r["PBResourceReference+resourceNameField"]) ?? "", EnumValue(doc, r["PBResourceReference+resourceTypeField"]));
            result[key] = result.GetValueOrDefault(key) + 1;
        }
        return result;
    }

    static void Append(NrbfDocument doc, GraphBuilder g, NrbfReference resource)
    {
        g.Commit();
        var list = ResourceList(doc);
        var array = doc.Array(list["_items"]) ?? throw new GdlFormatException("resource list has no items");
        int size = (int)((NrbfPrimitive)list["_size"]).Value;
        var items = array.Items!.Take(size).ToList();
        items.Add(resource);
        array.Items = items;
        array.Lengths = [items.Count];
        list["_size"] = new NrbfPrimitive(PrimitiveType.Int32, items.Count);
        list["_version"] = new NrbfPrimitive(PrimitiveType.Int32, (int)((NrbfPrimitive)list["_version"]).Value + 1);
        doc.Reindex();
    }

    static void RequireNew(NrbfDocument doc, string name, int type)
    {
        if (string.IsNullOrEmpty(name)) throw new ArgumentException("resource name is empty");
        if (List(doc).Any(r => r.Name == name && r.Type == type)) throw new ArgumentException($"resource {name} (type {type}) already exists");
    }

    static NrbfClass ResourceList(NrbfDocument doc)
    {
        var set = doc.Class(doc.Root["resourceSetField"]) ?? throw new GdlFormatException("project has no ResourceSet");
        return doc.Class(set["resourcesField"]) ?? throw new GdlFormatException("ResourceSet has no resource list");
    }

    static IEnumerable<NrbfClass> Resources(NrbfDocument doc)
    {
        var list = ResourceList(doc);
        int size = (int)((NrbfPrimitive)list["_size"]).Value;
        foreach (var item in doc.Array(list["_items"])?.Items?.Take(size) ?? [])
            if (doc.Resolve(item) is NrbfClass c) yield return c;
    }

    static int EnumValue(NrbfDocument doc, NrbfValue v) =>
        doc.Resolve(v) is NrbfClass c && c.Has("value__") && doc.Resolve(c["value__"]) is NrbfPrimitive p ? Convert.ToInt32(p.Value) : -1;

    /// <summary>Width, height and the bit depth GUI Designer records (32 with alpha, 24 without) from the PNG header.</summary>
    static (int Width, int Height, int BitDepth) PngInfo(byte[] png)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (png.Length < 33 || !png.AsSpan(0, 8).SequenceEqual(signature) || BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(12)) != 0x49484452)
            throw new ArgumentException("image must be a PNG file");
        int width = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), height = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20));
        int depth = png[24], color = png[25];
        if (width <= 0 || height <= 0 || depth != 8 || color is not (2 or 6))
            throw new ArgumentException("only 8-bit RGB or RGBA PNG images are supported");
        return (width, height, color == 6 ? 32 : 24);
    }
}

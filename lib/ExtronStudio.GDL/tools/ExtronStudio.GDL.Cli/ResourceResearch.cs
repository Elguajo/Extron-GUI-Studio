using System.Globalization;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Generation;
using ExtronStudio.Gdl.Nrbf;

/// <summary>
/// Phase 4 research (01-004, plan 7.2): what the ResourceSet holds and which resources the project refers to.
/// A resource counts as used when some PBResourceReference* names it with the same resource type.
/// </summary>
static class ResourceResearch
{
    public sealed record Row(string Kind, int Type, string Name, int Size, long Data, string Detail, bool IsDefault, int Author, int Refs);

    public static List<Row> Inventory(NrbfDocument doc, out Dictionary<(string, int), int> references)
    {
        references = [];
        foreach (var r in doc.Walk().OfType<NrbfClass>().Where(c => c.Metadata.ShortName.StartsWith("PBResourceReference", StringComparison.Ordinal)))
        {
            var name = doc.Resolve(r["PBResourceReference+resourceNameField"]) is NrbfString s ? s.Value : "";
            var key = (name, Enum(doc, r["PBResourceReference+resourceTypeField"]));
            references[key] = references.GetValueOrDefault(key) + 1;
        }
        var rows = new List<Row>();
        var set = doc.Class(doc.Root["resourceSetField"]);
        if (set is null) return rows;
        var list = doc.Class(set["resourcesField"]);
        if (list is null || doc.Array(list["_items"])?.Items is not { } items) return rows;
        int size = (int)((NrbfPrimitive)list["_size"]).Value;
        foreach (var item in items.Take(size))
        {
            if (doc.Resolve(item) is not NrbfClass res) continue;
            string name = doc.Resolve(res["PBResource+nameField"]) is NrbfString n ? n.Value : "";
            int type = Enum(doc, res["PBResource+typeField"]);
            var (bytes, detail) = Data(doc, res);
            rows.Add(new Row(res.Metadata.ShortName.Replace("Resource", ""), type, name, Int(doc, res["PBResource+sizeField"]), bytes, detail,
                Bool(doc, res["PBResource+mIsDefault"]), Enum(doc, res["PBResource+authorField"]), references.GetValueOrDefault((name, type))));
        }
        return rows;
    }

    public static void Print(string path, bool all)
    {
        var doc = GdlFile.Open(path).Project;
        var rows = Inventory(doc, out var refs);
        Console.WriteLine(path);
        foreach (var g in rows.GroupBy(r => r.Kind).OrderBy(g => g.Key))
        {
            var used = g.Where(r => r.Refs > 0).ToList();
            Console.WriteLine($"  {g.Key,-7} {g.Count(),3} resources, used {used.Count,3}; data {Kb(g.Sum(r => r.Data))}, used {Kb(used.Sum(r => r.Data))}, " +
                              $"default {g.Count(r => r.IsDefault)}, authors {string.Join("/", g.Select(r => r.Author).Distinct().Order())}");
        }
        var unused = rows.Where(r => r.Refs == 0).ToList();
        Console.WriteLine($"  total   {rows.Count} resources, data {Kb(rows.Sum(r => r.Data))}; unused {unused.Count}, {Kb(unused.Sum(r => r.Data))}");
        var missing = refs.Where(kv => kv.Key.Item1 != "" && !rows.Any(r => r.Name == kv.Key.Item1 && r.Type == kv.Key.Item2)).ToList();
        Console.WriteLine($"  references {refs.Values.Sum()} ({refs.Count} distinct, {refs.Where(k => k.Key.Item1 == "").Sum(k => k.Value)} with empty names), " +
                          $"to missing resources: {(missing.Count == 0 ? "none" : string.Join(", ", missing.Select(m => $"{m.Key.Item1} (type {m.Key.Item2}) x{m.Value}")))}");
        foreach (var r in rows.Where(r => all || r.Refs > 0 || r.Kind != "PBBorder"))
            Console.WriteLine($"    {(r.Refs > 0 ? "used " + r.Refs.ToString(CultureInfo.InvariantCulture).PadLeft(3) : "unused  ")} {r.Kind,-8} t{r.Type} {r.Name,-34} size {r.Size,8} data {r.Data,8} {r.Detail}{(r.IsDefault ? " default" : "")}");
    }

    /// <summary>Writes each resource's data bytes to <paramref name="dir"/> for local analysis (not for redistribution).</summary>
    public static void Extract(string path, string dir)
    {
        var doc = GdlFile.Open(path).Project;
        Directory.CreateDirectory(dir);
        var set = doc.Class(doc.Root["resourceSetField"])!;
        var list = doc.Class(set["resourcesField"])!;
        int size = (int)((NrbfPrimitive)list["_size"]).Value;
        foreach (var item in doc.Array(list["_items"])!.Items!.Take(size))
        {
            if (doc.Resolve(item) is not NrbfClass res) continue;
            var data = doc.Resolve(res["PBResource+dataField"]);
            var bytes = data switch
            {
                NrbfArray a => a.PrimitiveData,
                NrbfClass c when c.Has("Data") => doc.Array(c["Data"])?.PrimitiveData,
                _ => null,
            };
            if (bytes is null) continue;
            string name = string.Concat(((NrbfString)doc.Resolve(res["PBResource+nameField"])).Value.Split(Path.GetInvalidFileNameChars()));
            File.WriteAllBytes(Path.Combine(dir, $"{res.Metadata.ShortName}-{name}.bin"), bytes);
            Console.WriteLine($"{res.Metadata.ShortName,-16} {name,-40} {bytes.Length,8}  {Convert.ToHexString(bytes.AsSpan(0, Math.Min(8, bytes.Length)))}");
        }
    }

    static (long Bytes, string Detail) Data(NrbfDocument doc, NrbfClass res)
    {
        string extra = res.Metadata.ShortName switch
        {
            "PBImageResource" => $"{Int(doc, res["widthField"])}x{Int(doc, res["heightField"])} {Int(doc, res["bitDepthField"])}bpp",
            "PBFontResource" => $"{Str(doc, res, "familyNameField")} / {Str(doc, res, "styleNameField")} file {Str(doc, res, "embeddedFileNameField")}",
            _ => "",
        };
        var data = doc.Resolve(res["PBResource+dataField"]);
        return data switch
        {
            NrbfArray a => (a.PrimitiveData?.Length ?? a.TotalLength, $"byte[] {extra}"),
            NrbfClass c when c.Has("Data") && doc.Array(c["Data"]) is { } d => (d.PrimitiveData?.Length ?? d.TotalLength, $"{c.Metadata.ShortName} {extra}"),
            NrbfClass c => (0, $"{c.Metadata.ShortName} {Border(doc, c)} {extra}"),
            NrbfNull => (0, $"null {extra}"),
            _ => (0, extra),
        };
    }

    static string Border(NrbfDocument doc, NrbfClass c) => c.Metadata.ShortName != "PBBorderInfo" ? ""
        : $"shape {Enum(doc, c["typeField"])} style {Enum(doc, c["styleField"])} r{Int(doc, c["cornerRadiusField"])} t{Int(doc, c["thicknessField"])} d{Int(doc, c["depthField"])}";

    static string Str(NrbfDocument doc, NrbfClass c, string member) => c.Has(member) && doc.Resolve(c[member]) is NrbfString s ? s.Value : "-";
    static int Int(NrbfDocument doc, NrbfValue v) => doc.Resolve(v) is NrbfPrimitive p ? Convert.ToInt32(p.Value, CultureInfo.InvariantCulture) : 0;
    static bool Bool(NrbfDocument doc, NrbfValue v) => doc.Resolve(v) is NrbfPrimitive { Value: true };
    static int Enum(NrbfDocument doc, NrbfValue v) => doc.Resolve(v) is NrbfClass c && c.Has("value__") ? Int(doc, c["value__"]) : -1;
    static string Kb(long bytes) => $"{bytes / 1024.0:0.0} KB";

    /// <summary>Phase 4 research edits on a copy: res-prune, res-add-image, res-add-font, res-add-border, res-use-font.</summary>
    public static int Edit(string command, string[] a)
    {
        var gdl = GdlFile.Open(a[0]);
        var doc = gdl.Project;
        string note;
        switch (command)
        {
            case "res-prune":
                bool keepDefaults = a.Contains("--keep-defaults");
                var removed = GdlResources.RemoveUnused(doc, keepDefaults ? r => !r.IsDefault : null);
                note = $"removed {removed.Count}: {string.Join(", ", removed.Take(12))}{(removed.Count > 12 ? ", ..." : "")}";
                break;
            case "res-add-image":
                GdlResources.AddImage(doc, a[2], File.ReadAllBytes(a[3]), Path.GetFileName(a[3]));
                note = $"image {a[2]}";
                if (a.Length > 5 && a[4] == "--page-background")
                {
                    var page = Named(doc, a[5]);
                    page["PBControl+backgroundImageField"] = ImageReference(doc, a[2]);
                    note += $", background of page {a[5]}";
                }
                break;
            case "res-add-font":
                GdlResources.AddFont(doc, a[2], File.ReadAllBytes(a[3]), Path.GetFileName(a[3]));
                note = $"font {GdlResources.FontResourceName(a[2])}";
                if (a.Length > 5 && a[4] == "--control") note += ", " + UseFont(doc, a[5], a[2]);
                break;
            case "res-use-font":
                note = UseFont(doc, a[2], a[3]);
                break;
            case "res-add-border":
                int radius = int.Parse(a[3], CultureInfo.InvariantCulture), thickness = int.Parse(a[4], CultureInfo.InvariantCulture);
                GdlResources.AddBorder(doc, a[2], radius, thickness);
                note = $"border {a[2]} r{radius} t{thickness}";
                if (a.Length > 6 && a[5] == "--control")
                {
                    var c = Named(doc, a[6]);
                    var reference = doc.Class(c["PBControl+borderField"]) ?? throw new ArgumentException($"{a[6]} has no border reference");
                    SetString(doc, reference, "PBResourceReference+resourceNameField", a[2]);
                    note += $", used by {a[6]}";
                }
                break;
            case "res-preview":
            {
                var g = GraphBuilder.Extend(doc);
                byte[] preview = a[2] == "empty" ? [] : File.ReadAllBytes(a[2]);
                doc.Root["previewImageStreamField"] = g.Obj("Bitmap", ("Data", g.Bytes(preview)));
                g.Commit();
                note = $"previewImageStreamField = Bitmap with {preview.Length} bytes";
                break;
            }
            default: throw new ArgumentException(command);
        }
        doc.Reindex();
        gdl.DropBuild();
        gdl.Save(a[1]);
        var bytes = File.ReadAllBytes(a[1]);
        Console.WriteLine($"{a[1]}  {bytes.Length} bytes  sha256 {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))}");
        Console.WriteLine($"  {command}: {note}");
        return 0;
    }

    /// <summary>Points a control's font (or every state font of a button) at <paramref name="family"/> and its resource name.</summary>
    static string UseFont(NrbfDocument doc, string control, string family)
    {
        var c = control == "@project" ? doc.Root : Named(doc, control);
        var fonts = new List<NrbfClass>();
        if (control == "@project" && doc.Class(c["projectFont"]) is { } projectFont) fonts.Add(projectFont);
        if (c.Has("PBControl+fontField") && doc.Class(c["PBControl+fontField"]) is { } own) fonts.Add(own);
        if (c.Has("PBControlBase+statesField") && doc.Class(c["PBControlBase+statesField"]) is { } states
            && doc.Class(states["mItems"]) is { } list && doc.Array(list["_items"])?.Items is { } items)
            foreach (var s in items.Select(doc.Class).OfType<NrbfClass>())
                if (doc.Class(s["fontField"]) is { } f) fonts.Add(f);
        foreach (var f in fonts)
        {
            SetString(doc, f, "nameField", family);
            var reference = doc.Class(f["fontResourceReferenceField"]) ?? throw new ArgumentException("font has no resource reference");
            SetString(doc, reference, "PBResourceReference+resourceNameField", GdlResources.FontResourceName(family));
        }
        return $"{fonts.Count} font(s) of {control} -> {family}";
    }

    static NrbfReference ImageReference(NrbfDocument doc, string name)
    {
        var g = GraphBuilder.Extend(doc);
        var r = g.Obj("PBResourceReferenceImage", ("PBResourceReference+resourceNameField", name),
            ("PBResourceReference+resourceTypeField", GdlResources.ImageType), ("PBObject+typeField", 21));
        g.Commit();
        return r;
    }

    /// <summary>Replaces a string member; a string shared with other records gets its own new record instead.</summary>
    static void SetString(NrbfDocument doc, NrbfClass owner, string member, string value)
    {
        if (owner[member] is NrbfString own && !doc.Walk().OfType<NrbfReference>().Any(r => r.IdRef == own.Id)) { own.Value = value; return; }
        int id = doc.Objects.Keys.Max(Math.Abs) + 1;
        owner[member] = new NrbfString { Id = id, Value = value };
        doc.Reindex();
    }

    static NrbfClass Named(NrbfDocument doc, string name) =>
        doc.Classes().FirstOrDefault(c => c.Has("PBControlBase+nameField") && doc.Resolve(c["PBControlBase+nameField"]) is NrbfString s && s.Value == name)
        ?? throw new ArgumentException($"control or page {name} not found");
}

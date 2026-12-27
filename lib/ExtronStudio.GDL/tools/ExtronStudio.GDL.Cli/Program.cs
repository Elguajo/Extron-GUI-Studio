using System.Security.Cryptography;
using System.Text;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Generation;
using ExtronStudio.Gdl.Nrbf;

Console.OutputEncoding = Encoding.UTF8;

const string Usage = """
    gdl inspect <file.gdl>...      container entries, hashes, NRBF statistics, pages and controls
    gdl roundtrip <file.gdl>...    read and write back in memory; exit 1 unless every file is byte-identical
    gdl create-home <home.json> <out.gdl> [--id <guid>] [--font <family> <file.ttf>] [--designer-defaults]
                                   generate the Home project with a new project id (or the given one);
                                   --font embeds a free font (OFL and similar) as the project font;
                                   --designer-defaults writes what GUI Designer gives a new object (E-029; page so far);
                                   the output file must not exist
    gdl rename <in.gdl> <out.gdl> <name>    copy with a new project name (drops the build entry)
    gdl project <file.gdl>...      every PBProject member with its value (phase 3 research)
    gdl set <in.gdl> <out.gdl> <member[.member...]> <value|null>
                                   copy with one primitive or string member changed, or a member set to null
                                   (drops the build entry; research only)
    gdl resources <file.gdl>... [--all]
                                   ResourceSet inventory: kinds, sizes, references, unused data (phase 4)
    gdl resources <file.gdl> --extract <dir>
                                   write each resource's data bytes to dir (local analysis only)
    gdl res-prune <in> <out> [--keep-defaults]      remove resources nothing refers to (research copy)
    gdl res-add-image <in> <out> <name> <file.png> [--page-background <page>]
    gdl res-add-font <in> <out> <family> <file.ttf> [--control <name>]   free fonts only (OFL and similar)
    gdl res-use-font <in> <out> <control> <family>  point a control's fonts (or @project) at a family
    gdl res-add-border <in> <out> <name> <radius> <thickness> [--control <name>]
    gdl res-preview <in> <out> <file.png|empty>     previewImageStreamField as a Bitmap
    gdl classes <file.gdl>... [--class <PBName>...]
                                   control classes and instance counts; with --class every member and its values (phase 5)
    gdl set-control <in> <out> <control> <member=value>...   primitive members of one control (research copy)
    gdl dump <file.gdl> <object>    every member of one named page, popup or control, nested objects included
    gdl graph-stats <file.gdl>...  record ids, metadata definitions and shared references (phase 3)
    gdl graph <in.gdl> <out.gdl> <variant>
                                   copy with one structural change (research only):
                                   ids-dense | ids-dense-no-mirror | ids-gaps | ids-reverse | ids-mirror-one |
                                   ids-mirror-class | meta-repeat | share-string | share-color
    """;

if (args.Length < 2) { Console.Error.WriteLine(Usage); return 2; }
var files = args[1..];
try
{
    return args[0] switch
    {
        "inspect" => Inspect(files),
        "roundtrip" => RoundTrip(files),
        "create-home" when files.Length >= 2 => CreateHome(files),
        "project" => Project(files),
        "classes" when files.Length >= 1 => ObjectResearch.Classes(files),
        "set-control" when files.Length >= 4 => ObjectResearch.SetControl(files),
        "dump" when files.Length == 2 => ObjectResearch.Dump(files),
        "set" when files.Length == 4 => Set(files[0], files[1], files[2], files[3]),
        "rename" when files.Length == 3 => Rename(files[0], files[1], files[2]),
        "graph-stats" => GraphStats(files),
        "resources" when files.Length == 3 && files[1] == "--extract" => Extract(files[0], files[2]),
        "resources" => Resources(files),
        "res-preview" when files.Length == 3 => ResourceResearch.Edit(args[0], files),
        "res-prune" when files.Length >= 2 => ResourceResearch.Edit(args[0], files),
        "res-add-image" when files.Length is 4 or 6 => ResourceResearch.Edit(args[0], files),
        "res-add-font" when files.Length is 4 or 6 => ResourceResearch.Edit(args[0], files),
        "res-use-font" when files.Length == 4 => ResourceResearch.Edit(args[0], files),
        "res-add-border" when files.Length is 5 or 7 => ResourceResearch.Edit(args[0], files),
        "graph" when files.Length == 3 => GraphResearch.Transform(files[0], files[1], files[2]),
        _ => Fail(Usage),
    };
}
catch (Exception e) when (e is GdlFormatException or IOException or UnauthorizedAccessException
    or System.Text.Json.JsonException or ArgumentException or NotSupportedException or FormatException)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 1;
}

static int Extract(string file, string dir) { ResourceResearch.Extract(file, dir); return 0; }

static int Resources(string[] files)
{
    bool all = files.Contains("--all");
    foreach (var f in files.Where(f => f != "--all")) ResourceResearch.Print(f, all);
    return 0;
}

static int GraphStats(string[] files) { foreach (var f in files) GraphResearch.Stats(f); return 0; }

static int Fail(string message) { Console.Error.WriteLine(message); return 2; }

static string Sha(ReadOnlySpan<byte> b) => Convert.ToHexString(SHA256.HashData(b));

static int Inspect(string[] files)
{
    foreach (var path in files)
    {
        var bytes = File.ReadAllBytes(path);
        var gdl = GdlFile.Load(bytes);
        var doc = gdl.Project;
        Console.WriteLine($"{path}");
        Console.WriteLine($"  file       {bytes.Length} bytes  sha256 {Sha(bytes)}");
        foreach (var e in gdl.Archive.Entries)
        {
            var data = e.ReadData();
            Console.WriteLine($"  entry      {e.Name}  {e.CompressedData.Length} -> {data.Length} bytes  crc {e.Crc:X8}  sha256 {Sha(data)}");
        }
        foreach (var l in doc.Libraries.Values.OrderBy(l => l.Id))
            Console.WriteLine($"  library    {l.Id}: {l.Name}");
        var kinds = doc.Walk().GroupBy(r => r.RecordType).OrderBy(g => g.Key).Select(g => $"{(int)g.Key}:{g.Count()}");
        Console.WriteLine($"  records    {string.Join(" ", kinds)}");
        Console.WriteLine($"  root       {doc.Root} (header root id {doc.Header.RootId}, top-level index {doc.Records.IndexOf(doc.Root)})");
        var root = doc.Root;
        Console.WriteLine($"  project    {doc.String(root["nameField"])}");
        foreach (var page in Pages(doc))
        {
            var controls = Children(doc, page).ToList();
            Console.WriteLine($"  page       {Name(doc, page)} ({page.Metadata.ShortName}, object {Ids(doc, page)}, {controls.Count} controls)");
            foreach (var c in controls)
                Console.WriteLine($"    {c.Metadata.ShortName,-14} {Name(doc, c),-16} object {Ids(doc, c)}  record #{c.Id}");
        }
    }
    return 0;
}

static int RoundTrip(string[] files)
{
    int failed = 0;
    foreach (var path in files)
    {
        var bytes = File.ReadAllBytes(path);
        var archive = KpArchive.Read(bytes);
        var payload = archive.ProjectEntry.ReadData();
        var written = NrbfWriter.Write(NrbfReader.Read(payload));
        bool payloadSame = written.AsSpan().SequenceEqual(payload);
        bool fileSame = GdlFile.Load(bytes).ToBytes().AsSpan().SequenceEqual(bytes);
        Console.WriteLine($"{(payloadSame && fileSame ? "OK  " : "DIFF")} {path}  payload {(payloadSame ? "same" : "differs")}, file {(fileSame ? "same" : "differs")}  {Sha(bytes)}");
        if (!payloadSame || !fileSame) failed++;
    }
    return failed == 0 ? 0 : 1;
}

static int CreateHome(string[] a)
{
    string input = a[0], output = a[1];
    Guid? id = null;
    GdlFont? font = null;
    var defaults = GdlDefaults.Prototype;
    for (int i = 2; i < a.Length; i++)
    {
        if (a[i] == "--id" && i + 1 < a.Length) id = Guid.ParseExact(a[++i], "D");
        else if (a[i] == "--font" && i + 2 < a.Length) { font = GdlFont.Load(a[i + 1], a[i + 2]); i += 2; }
        else if (a[i] == "--designer-defaults") defaults = GdlDefaults.Designer;
        else throw new ArgumentException($"create-home: unexpected argument {a[i]}");
    }
    var bytes = HomeGenerator.CreateFile(HomeSpec.Load(input), id ?? Guid.NewGuid(), font: font, defaults: defaults);
    using (var f = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
        f.Write(bytes);
    var gdl = GdlFile.Open(output);
    var payload = gdl.Archive.ProjectEntry.ReadData();
    Console.WriteLine($"{output}  {bytes.Length} bytes  sha256 {Sha(bytes)}  ProjectGCP {payload.Length} bytes  sha256 {Sha(payload)}");
    Console.WriteLine($"  id {gdl.Project.String(gdl.Project.Root["idField"])}");
    if (font is not null)
        Console.WriteLine($"  font {font.ResourceName} from {font.FileName}, {font.Data.Length} bytes; {font.Copyright}");
    return 0;
}

static int Project(string[] files)
{
    foreach (var path in files)
    {
        var doc = GdlFile.Open(path).Project;
        Console.WriteLine(path);
        var root = doc.Root;
        for (int i = 0; i < root.Values.Length; i++)
            Console.WriteLine($"  {root.Metadata.MemberNames[i],-34} {Describe(doc, root.Values[i], 2)}");
    }
    return 0;
}

/// <summary>A short human-readable value: primitives and strings in full, objects with their small members.</summary>
static string Describe(NrbfDocument doc, NrbfValue value, int depth)
{
    var v = doc.Resolve(value);
    string shared = value is NrbfReference r ? $"->#{r.IdRef} " : "";
    switch (v)
    {
        case NrbfNull: return "null";
        case NrbfString s: return $"{shared}\"{s.Value}\"";
        case NrbfPrimitive p when p.Type == PrimitiveType.DateTime:
            var ticks = (long)((ulong)p.Value & 0x3FFFFFFFFFFFFFFF);
            return $"DateTime {new DateTime(ticks):yyyy-MM-dd HH:mm:ss.fffffff} (kind {(ulong)p.Value >> 62})";
        case NrbfPrimitive p: return $"{p.Type} {Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture)}";
        case NrbfArray a: return $"{shared}{a.ElementType.ClassName ?? a.ElementType.Primitive.ToString()}[{a.TotalLength}]";
        case NrbfClass c when c.Has("_items") && c.Has("_size"):
            return $"{shared}{c.Metadata.ShortName}#{c.Id} size {((NrbfPrimitive)c["_size"]).Value}";
        case NrbfClass c when depth > 0:
            var members = c.Metadata.MemberNames.Select((m, i) => $"{m}={Describe(doc, c.Values[i], depth - 1)}");
            return $"{shared}{c.Metadata.ShortName}#{c.Id} {{ {string.Join(", ", members)} }}";
        case NrbfClass c: return $"{shared}{c.Metadata.ShortName}#{c.Id}";
        default: return v.ToString() ?? "?";
    }
}

/// <summary>
/// Research edit: changes one member reached from the root by a dotted path. Primitives keep their type,
/// strings are replaced only when no other record refers to them, "null" clears a string or object member.
/// </summary>
static int Set(string input, string output, string path, string text)
{
    var gdl = GdlFile.Open(input);
    var doc = gdl.Project;
    var owner = doc.Root;
    var parts = path.Split('.');
    foreach (var part in parts[..^1])
        owner = doc.Class(owner[part]) ?? throw new ArgumentException($"{part} is not an object");
    string member = parts[^1];
    var old = owner[member];
    var target = doc.Resolve(old);
    if (text == "null")
    {
        if (target is NrbfPrimitive) throw new ArgumentException($"{member} is a primitive and cannot be null");
        owner[member] = NrbfNull.Instance;
    }
    else if (target is NrbfPrimitive p)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;
        p.Value = p.Type switch
        {
            PrimitiveType.Boolean => bool.Parse(text),
            PrimitiveType.Int32 => int.Parse(text, ci),
            PrimitiveType.Int64 or PrimitiveType.TimeSpan => long.Parse(text, ci),
            PrimitiveType.UInt64 => ulong.Parse(text, ci),
            PrimitiveType.DateTime => text.StartsWith("ticks:", StringComparison.Ordinal)
                ? ulong.Parse(text[6..], ci) : (ulong)DateTime.Parse(text, ci).Ticks,
            PrimitiveType.Double => double.Parse(text, ci),
            PrimitiveType.Single => float.Parse(text, ci),
            PrimitiveType.Int16 => short.Parse(text, ci),
            PrimitiveType.UInt16 => ushort.Parse(text, ci),
            PrimitiveType.Byte => byte.Parse(text, ci),
            _ => throw new ArgumentException($"{member}: primitive type {p.Type} is not supported"),
        };
    }
    else if (target is NrbfString s)
    {
        int refs = doc.Walk().OfType<NrbfReference>().Count(r => r.IdRef == s.Id);
        if (old is NrbfReference || refs > 0) throw new ArgumentException($"{member}: the string #{s.Id} is shared ({refs} references)");
        s.Value = text;
    }
    else if (target is NrbfNull)
    {
        // E-018, E-021: |id| must be unique; an inline value type may already hold -(max + 1).
        int id = doc.Objects.Keys.Max(Math.Abs) + 1;
        owner[member] = new NrbfString { Id = id, Value = text };
        doc.Reindex();
    }
    else throw new ArgumentException($"{member} is {target}; only primitives, strings and null are supported");
    gdl.DropBuild();
    gdl.Save(output);
    var bytes = File.ReadAllBytes(output);
    Console.WriteLine($"{output}  {bytes.Length} bytes  sha256 {Sha(bytes)}  {path} = {Describe(doc, owner[member], 0)}");
    return 0;
}

static int Rename(string input, string output, string name)
{
    var gdl = GdlFile.Open(input);
    if (gdl.Project.Resolve(gdl.Project.Root["nameField"]) is not NrbfString s)
        throw new GdlFormatException("project has no name string");
    s.Value = name;
    gdl.DropBuild();
    gdl.Save(output);
    var bytes = File.ReadAllBytes(output);
    Console.WriteLine($"{output}  {bytes.Length} bytes  sha256 {Sha(bytes)}");
    return 0;
}

static IEnumerable<NrbfClass> Pages(NrbfDocument doc)
{
    var root = doc.Root;
    foreach (var member in new[] { "pagesField", "popupPagesField" })
    {
        if (!root.Has(member) || doc.Resolve(root[member]) is not NrbfClass list) continue;
        foreach (var item in ListItems(doc, list)) yield return item;
    }
}

static IEnumerable<NrbfClass> Children(NrbfDocument doc, NrbfClass owner)
{
    foreach (var member in new[] { "controlsField", "PBPage+controlsField" })
    {
        if (!owner.Has(member) || doc.Resolve(owner[member]) is not NrbfClass list) continue;
        foreach (var item in ListItems(doc, list)) yield return item;
    }
}

/// <summary>Elements of a serialized List&lt;T&gt; (_items array, first _size entries).</summary>
static IEnumerable<NrbfClass> ListItems(NrbfDocument doc, NrbfClass list)
{
    if (!list.Has("_items") || !list.Has("_size") || doc.Array(list["_items"]) is not { Items: { } items }) yield break;
    int size = (int)((NrbfPrimitive)list["_size"]).Value, seen = 0;
    foreach (var item in items)
    {
        if (seen >= size) yield break;
        if (item is NrbfNullMultiple m) { seen += m.Count; continue; }
        seen++;
        if (doc.Resolve(item) is NrbfClass c) yield return c;
    }
}

/// <summary>Object ID and, for controls that have one, Control ID ("103, control 8101").</summary>
static string Ids(NrbfDocument doc, NrbfClass c)
{
    string? Find(Func<string, bool> match)
    {
        for (int i = 0; i < c.Values.Length; i++)
            if (match(c.Metadata.MemberNames[i]) && doc.Resolve(c.Values[i]) is NrbfPrimitive p)
                return Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture);
        return null;
    }
    var objectId = Find(m => m is "PBControlBase+idField" or "idField") ?? Find(m => m.EndsWith("+idField", StringComparison.Ordinal)) ?? "?";
    // GUI Designer shows and saves the PBControlBase copy when the copies differ (E-028)
    var controlId = Find(m => m == "PBControlBase+userIdField") ?? Find(m => m.EndsWith("userIdField", StringComparison.Ordinal));
    return controlId is null ? objectId : $"{objectId}, control {controlId}";
}

static string Name(NrbfDocument doc, NrbfClass c)
{
    foreach (var member in new[] { "nameField", "PBControl+nameField", "PBControlBase+nameField", "PBDrawObject+nameField" })
        if (c.Has(member) && doc.Resolve(c[member]) is NrbfString s) return s.Value;
    return "?";
}

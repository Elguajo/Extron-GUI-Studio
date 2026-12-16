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
    gdl create-home <home.json> <out.gdl>   generate the Home project; the output file must not exist
    gdl rename <in.gdl> <out.gdl> <name>    copy with a new project name (drops the build entry)
    """;

if (args.Length < 2) { Console.Error.WriteLine(Usage); return 2; }
var files = args[1..];
try
{
    return args[0] switch
    {
        "inspect" => Inspect(files),
        "roundtrip" => RoundTrip(files),
        "create-home" when files.Length == 2 => CreateHome(files[0], files[1]),
        "rename" when files.Length == 3 => Rename(files[0], files[1], files[2]),
        _ => Fail(Usage),
    };
}
catch (Exception e) when (e is GdlFormatException or IOException or UnauthorizedAccessException
    or System.Text.Json.JsonException or ArgumentException or NotSupportedException or FormatException)
{
    Console.Error.WriteLine($"error: {e.Message}");
    return 1;
}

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
            Console.WriteLine($"  page       {Name(doc, page)} ({page.Metadata.ShortName}, {controls.Count} controls)");
            foreach (var c in controls)
                Console.WriteLine($"    {c.Metadata.ShortName,-14} {Name(doc, c)}");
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

static int CreateHome(string input, string output)
{
    var bytes = HomeGenerator.CreateFile(HomeSpec.Load(input));
    using (var f = new FileStream(output, FileMode.CreateNew, FileAccess.Write))
        f.Write(bytes);
    var payload = GdlFile.Open(output).Archive.ProjectEntry.ReadData();
    Console.WriteLine($"{output}  {bytes.Length} bytes  sha256 {Sha(bytes)}  ProjectGCP {payload.Length} bytes  sha256 {Sha(payload)}");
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

static string Name(NrbfDocument doc, NrbfClass c)
{
    foreach (var member in new[] { "nameField", "PBControl+nameField", "PBControlBase+nameField", "PBDrawObject+nameField" })
        if (c.Has(member) && doc.Resolve(c[member]) is NrbfString s) return s.Value;
    return "?";
}

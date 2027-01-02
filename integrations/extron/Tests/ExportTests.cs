using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Editor.Core.Model;
using Extron.Studio.Export;

// The parts Extron GUI Studio adds to the run: --export (GDL, EXUI/5 and .sgdl) and --extron (the editor's windows)
internal static partial class Program
{
    static partial void AddIntegration(Dictionary<string, Action<Document, string>> parts)
    {
        parts["--export"] = (_, dir) => { CheckSgdl(dir); CheckExport(StudioHome(), Document.Read(StudioHome()), dir); };
        parts["--extron"] = (_, dir) => CheckExtronWindows(Document.Read(StudioHome()), dir);
    }

    // Studio's own Home, with the touch panel it is for
    static string StudioHome() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));

    // As a program without Studio's rules hands it on: an element may lack its number
    static Document WithoutRules(string project)
    {
        var rules = ProjectSetup.Current;
        ProjectSetup.Current = rules with { Numbers = [] };
        try { return Document.Read(project); }
        finally { ProjectSetup.Current = rules; }
    }

    // Looked up once: the export checks point the kit's variable at a wrong folder for a while
    static readonly bool Kit = ExporterKit.Find(out _) is not null;

    // EXTRON_STUDIO_DONORS: the donors.json of the A/B checks, which need ExporterKit. EXTRON_STUDIO_EXUI: a package made by studio/extron/export.py.
    static void CheckExport(string home, Document doc, string dir)
    {
        Console.WriteLine($"ExporterKit {(Kit ? "found" : "not found")}");
        string? registry = Environment.GetEnvironmentVariable("EXTRON_STUDIO_DONORS"), reference = Environment.GetEnvironmentVariable("EXTRON_STUDIO_EXUI");
        CheckNativeExport(doc, dir);
        var original = JsonNode.Parse(home)!;
        Check(JsonNode.DeepEquals(original, GdlView(Document.Read(doc.Serialize()))), "Home round trip");
        Reject(() => Document.Read(doc.Serialize().Replace("jilo/4", "extron-studio/99")), "unknown schema");
        if (!Kit)
        {
            if (registry is not null) throw new ArgumentException("A/B export checks need ExporterKit: " + Problem());
            Console.WriteLine($"SKIP EXUI and GDL export checks: {Problem()}");
            return;
        }
        string before = doc.Serialize();
        var package = Path.Combine(dir, "A.exui");
        StudioExporter.ExportExui(doc, package);
        Check(doc.Serialize() == before, "source unchanged");
        using (var zip = ZipFile.OpenRead(package))
        {
            using var stream = zip.GetEntry("screen.json")!.Open();
            var screen = JsonNode.Parse(stream)!;
            if (reference is not null)
            {
                var expected = JsonNode.Parse(File.ReadAllText(reference))!;
                using var manifest = zip.GetEntry("manifest.json")!.Open();
                Check(JsonNode.DeepEquals(screen, expected["screen"]) &&
                    JsonNode.DeepEquals(JsonNode.Parse(manifest), expected["manifest"]), "JS reference EXUI/5");
            }
            var mute = screen["elements"]![2]!;
            Check(mute["controlId"]!.GetValue<int>() == 8101 &&
                mute["states"]![1]!["role"]!.GetValue<string>() == "feedback", "Mute identity and states");
        }
        Reject(() => StudioExporter.ExportExui(doc, package), "EXUI overwrite");
        var invalid = doc.Snapshot();
        invalid["layers"]![3]!["integrations"]!["extron"]!["ids"]!["controlId"] = 8101;
        string bad = Path.Combine(dir, "bad.exui");
        Reject(() => StudioExporter.ExportExui(Document.Read(Envelope(invalid)), bad), "duplicate ID");
        Check(!File.Exists(bad), "rejected package not published");
        // 05-112: the kit has the same range
        invalid["layers"]![3]!["integrations"]!["extron"]!["ids"]!["controlId"] = 70000;
        Reject(() => StudioExporter.ExportExui(Document.Read(Envelope(invalid)), bad), "Control ID out of range");
        Check(!File.Exists(bad), "a package with a wrong Control ID is not published");
        // Copied and put in another order, a layer still goes out, its place in the package follows the order
        var arranged = Document.Read(doc.DuplicateLayer("mute").Document.ReorderLayer("volume", "mute", above: false).Serialize());
        string order = Path.Combine(dir, "arranged.exui");
        StudioExporter.ExportExui(arranged, order);
        using (var zip = ZipFile.OpenRead(order))
        {
            using var stream = zip.GetEntry("screen.json")!.Open();
            var controls = JsonNode.Parse(stream)!["elements"]!.AsArray().Select(e => e!["controlId"]?.GetValue<int>()).Where(id => id is not null);
            Check(controls.SequenceEqual([8102, 8101, 8103]), "EXUI/5 accepts a copy and a new order");
        }
        // 05-110: the package gets whole pixels too, and the window says so
        string source = Path.Combine(dir, "half.json"), halfPackage = Path.Combine(dir, "half.exui");
        File.WriteAllText(source, doc.WithRect("mute", new(589.5, 100, 101, 50)).Serialize());
        string status = Extron.Studio.ExportWindow.Export(source, halfPackage, "", gdl: false);
        using (var zip = ZipFile.OpenRead(halfPackage))
        {
            using var stream = zip.GetEntry("screen.json")!.Open();
            Check(JsonNode.Parse(stream)!["elements"]![2]!["rect"]!.ToJsonString() == "[590,100,101,50]" && status.Contains("whole pixels") && status.EndsWith("Mute."), $"EXUI/5 has whole pixels: {status}");
        }
        // 05-116: the same project in a ZIP package gives the same package for the kit
        string packed = Path.Combine(dir, "half-packed.sgdl"), packedPackage = Path.Combine(dir, "half-packed.exui");
        File.WriteAllBytes(packed, Pack(("project.json", System.Text.Encoding.UTF8.GetBytes(Document.Read(File.ReadAllText(source)).AsJilo5().Serialize()))));
        Extron.Studio.ExportWindow.Export(packed, packedPackage, "", gdl: false);
        string Screen(string package)
        {
            using var zip = ZipFile.OpenRead(package);
            using var stream = zip.GetEntry("screen.json")!.Open();
            return JsonNode.Parse(stream)!.ToJsonString();
        }
        Check(Screen(packedPackage) == Screen(halfPackage), "EXUI/5 from a packed project is that of the plain one");
        // The kit has no pages: links are not left out quietly
        string interactive = Path.Combine(dir, "interactive.exui");
        Reject(() => StudioExporter.ExportExui(Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"))), interactive), "no lossy interactive export");
        Check(!File.Exists(interactive), "interactive package absent");
        if (registry is null) { Console.WriteLine("SKIP the A/B checks of ExporterKit: EXTRON_STUDIO_DONORS does not name a donors.json"); return; }
        var b = doc.Snapshot();
        var feedback = b["layers"]![2]!["states"]!["feedback"]!;
        feedback["text"] = "Audio Muted";
        feedback["fill"] = "#B23952";
        var output = Path.Combine(dir, "A.gdl");
        var result = StudioExporter.ExportGdl(doc, output, registry);
        Verify(result, "9A01A4ABA2879C7E30514F232E4895E8308113290A95E94CE9B6B97B6DBEAB8E");
        Reject(() => StudioExporter.ExportGdl(doc, output, registry), "GDL overwrite");
        string packageB = Path.Combine(dir, "B.exui");
        StudioExporter.ExportExui(Document.Read(Envelope(b)), packageB);
        Verify(StudioExporter.ConvertExui(packageB, Path.Combine(dir, "B.gdl"), registry),
            "1F7E9B6684D97083AAE84F32837BF6D83A2A2311B8D28F06CB6B42A1562F375C");
        var evidence = Environment.GetEnvironmentVariable("EXTRON_STUDIO_AB_OUT");
        if (!string.IsNullOrWhiteSpace(evidence))
        {
            Directory.CreateDirectory(evidence);
            foreach (string name in new[] { "A.gdl", "B.gdl" })
                File.Copy(Path.Combine(dir, name), Path.Combine(evidence, name));
        }
    }

    // The project with the panel and the numbers where versions 1 to 3 had them
    static JsonNode GdlView(Document document)
    {
        var data = document.Snapshot();
        Check(data["canvas"]!["preset"]!.ToString() == document.Preset && data.Remove("canvas") && !data.ContainsKey("integrations"), "Home has its panel, and no rules of the numbers");
        data["profile"] = document.Preset;
        foreach (var element in data["layers"]!.AsArray().Append(data["page"]).Select(one => one!.AsObject()))
        {
            element["objectId"] = element.Id("objectId");
            if (element != data["page"]) element["controlId"] = element.FindId("controlId");
            element.Remove("integrations");
        }
        return data;
    }

    static string Problem() { ExporterKit.Find(out var problem); return problem; }

    static void Verify(ExportResult result, string digest)
    {
        Check(result.Checks == 71 && File.Exists(result.Path + ".report.json") &&
            result.Sha256 == digest && Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(result.Path))) == digest,
            $"{Path.GetFileName(result.Path)} report, 71 checks and reference hash");
    }
}

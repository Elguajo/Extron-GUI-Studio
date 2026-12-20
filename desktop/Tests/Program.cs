using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Extron.Studio.Windows;

internal static partial class Program
{
    // 04-013: one build. Checks that need ExporterKit run only where the kit is found; Studio-side checks run everywhere.
    static readonly bool Kit = ExporterKit.Find(out _) is not null;

    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Console.WriteLine($"PASS {message}");
    }

    static void Reject(Action action, string message)
    {
        try { action(); }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException ||
            ex.GetType().Name is "ExuiException" or "AdapterException" or "ScreenSpecException")
        {
            Console.WriteLine($"PASS {message} ({ex.Message})");
            return;
        }
        throw new Exception($"Accepted invalid case: {message}");
    }

    [STAThread]
    static void Main(string[] args)
    {
        Check(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
            System.Runtime.InteropServices.Architecture.X64, "x64 Windows process");
        var window = new ExportWindow();
        window.Measure(new System.Windows.Size(740, 500));
        Check(window.Content != null, "WPF XAML loaded");
        window.Close();
        var dir = Directory.CreateTempSubdirectory("StudioTests-");
        try { Run(dir.FullName, args); }
        finally { dir.Delete(true); }
    }

    static void Run(string dir, string[] args)
    {
        // Looked up here: the export checks point the kit's variable at a wrong folder for a while, and a part that
        // starts with them would otherwise take that for the answer.
        Console.WriteLine($"ExporterKit {(Kit ? "found" : "not found")}");
        var home = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));
        var doc = StudioDocument.Read(StudioDocument.Read(home).Serialize());
        if (args is ["--canvas"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckSharedCanvas();
            CheckGroupSelection(doc);
            return;
        }
        // The run's parts share only the sample, so separate processes can take them at once (desktop/README.ru.md)
        if (args is ["--core"]) { CheckCore(doc, dir); return; }
        if (args is ["--window"]) { CheckWindow(doc, dir); return; }
        if (args is ["--export", .. var rest]) { CheckExport(home, doc, dir, rest); return; }
        CheckCore(doc, dir);
        CheckWindow(doc, dir);
        CheckExport(home, doc, dir, args);
    }

    static void CheckCore(StudioDocument doc, string dir)
    {
        CheckBehavior(doc, dir);
        CheckIdentities(doc, dir);
        CheckArrangement(doc, dir);
        CheckScreenMove(doc);
        CheckDocumentModel(doc);
        CheckHistory(doc);
        CheckStorage(doc, dir);
        CheckHistoryMemory();
        CheckAgent(dir);
    }

    static void CheckWindow(StudioDocument doc, string dir)
    {
        CheckEditor(doc);
        CheckProjectWindow(dir);
        CheckMainScenario(doc, dir);
        CheckMoveResize(doc);
        CheckSharedCanvas();
        CheckGroupSelection(doc);
        CheckPanelActions(doc);
    }

    static void CheckExport(string home, StudioDocument doc, string dir, string[] args)
    {
        CheckNativeExport(doc, dir);
        var original = JsonNode.Parse(home)!;
        Check(JsonNode.DeepEquals(original, StudioDocument.Read(doc.Serialize()).Snapshot()), "Home round trip");
        Reject(() => StudioDocument.Read(doc.Serialize().Replace("studio/1", "studio/99")), "unknown schema");
        if (!Kit)
        {
            if (args.Length != 0) throw new ArgumentException("A/B export checks need ExporterKit: " + Problem());
            Console.WriteLine($"SKIP EXUI and GDL export checks: {Problem()}");
            return;
        }
        var package = Path.Combine(dir, "A.exui");
        StudioExporter.ExportExui(doc, package);
        Check(JsonNode.DeepEquals(original, doc.Snapshot()), "source unchanged");
        using (var zip = ZipFile.OpenRead(package))
        {
            using var stream = zip.GetEntry("screen.json")!.Open();
            var screen = JsonNode.Parse(stream)!;
            if (args.Length > 1)
            {
                var expected = JsonNode.Parse(File.ReadAllText(args[1]))!;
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
        invalid["layers"]![3]!["controlId"] = 8101;
        string bad = Path.Combine(dir, "bad.exui");
        Reject(() => StudioExporter.ExportExui(StudioDocument.Read(invalid.ToJsonString()), bad), "duplicate ID");
        Check(!File.Exists(bad), "rejected package not published");
        if (args.Length == 0) return;
        string registry = args[0];
        var b = doc.Snapshot();
        var feedback = b["layers"]![2]!["states"]!["feedback"]!;
        feedback["text"] = "Audio Muted";
        feedback["fill"] = "#B23952";
        var output = Path.Combine(dir, "A.gdl");
        var result = StudioExporter.ExportGdl(doc, output, registry);
        Verify(result, "9A01A4ABA2879C7E30514F232E4895E8308113290A95E94CE9B6B97B6DBEAB8E");
        Reject(() => StudioExporter.ExportGdl(doc, output, registry), "GDL overwrite");
        string packageB = Path.Combine(dir, "B.exui");
        StudioExporter.ExportExui(StudioDocument.Read(b.ToJsonString()), packageB);
        Verify(StudioExporter.ConvertExui(packageB, Path.Combine(dir, "B.gdl"), registry),
            "1F7E9B6684D97083AAE84F32837BF6D83A2A2311B8D28F06CB6B42A1562F375C");
    }

    static string Problem() { ExporterKit.Find(out var problem); return problem; }

    static void Verify(ExportResult result, string digest)
    {
        Check(result.Checks == 71 && File.Exists(result.Path + ".report.json") &&
            result.Sha256 == digest && Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(result.Path))) == digest,
            $"{Path.GetFileName(result.Path)} report, 71 checks and reference hash");
    }
}

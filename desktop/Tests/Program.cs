using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Extron.Studio.Windows;

internal static partial class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Check(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
            System.Runtime.InteropServices.Architecture.X64, "x64 Windows process");
        // The theme stands on the application. This one runs no App and does not end with a window
        _ = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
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
        var home = ReadHome();
        var doc = StudioDocument.Read(StudioDocument.Read(home).Serialize());
        if (args is ["--canvas"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckSharedCanvas();
            CheckGroupSelection(doc);
            CheckAlignKeys();
            CheckSpacingCommands();
            CheckSizeCommands();
            CheckOrderCommands();
            CheckLayerStateCommands();
            CheckArrangePanel();
            CheckToolbar();
            CheckUsualTools();
            CheckPanelSections();
            CheckScreenNames();
            CheckCanvasTools(doc);
            CheckCanvasInput(doc);
            CheckToolChoice();
            CheckSmartHandles();
            CheckFieldDragTool();
            return;
        }
        // The run's parts share only the sample, so separate processes can take them at once (desktop/README.ru.md)
        if (args is ["--sides"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckSidePanels();
            CheckSideTabs();
            CheckSideWindows();
            return;
        }
        if (args is ["--dpi"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckDpi();
            CheckCanvasLoss();
            return;
        }
        if (args is ["--theme"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckThemes(dir);
            CheckCards();
            return;
        }
        if (args is ["--keys"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckKeys(dir);
            CheckShortcuts(dir);
            return;
        }
        if (args is ["--status"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckStatusLine(dir);
            CheckRowHover(dir);
            CheckLayerRows(dir);
            return;
        }
        if (args is ["--top"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckTopBar(dir);
            CheckAbout();
            CheckTabs(dir);
            CheckNewCanvas(dir);
            return;
        }
        if (args is ["--home"])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            CheckHome(dir);
            CheckHomeFiles(dir);
            return;
        }
        if (args is ["--control"] or ["--shots", _])
        {
            Environment.SetEnvironmentVariable("EXTRON_STUDIO_SETTINGS", Path.Combine(dir, "settings.json"));
            if (args is [_, var shots]) ShootControlBar(dir, shots); else { CheckControlBar(dir); CheckFieldDragWindow(); }
            return;
        }
        // --window without what --canvas, --sides, --status, --top, --control, --keys, --theme and --dpi check: run them all at once
        if (args is ["--editor"])
        {
            CheckEditorParts(doc, dir);
            CheckDialogs(dir);
            return;
        }
        if (args is ["--core"]) { CheckCore(doc, dir); return; }
        if (args is ["--window"]) { CheckWindow(doc, dir); return; }
        if (args is ["--export", .. var rest]) { CheckExport(home, doc, dir, rest); return; }
        CheckCore(doc, dir);
        CheckWindow(doc, dir);
        CheckExport(home, doc, dir, args);
    }

    static void CheckWindow(StudioDocument doc, string dir)
    {
        CheckEditorParts(doc, dir);
        CheckSharedCanvas();
        CheckGroupSelection(doc);
        CheckAlignKeys();
        CheckSpacingCommands();
        CheckSizeCommands();
        CheckOrderCommands();
        CheckLayerStateCommands();
        CheckArrangePanel();
        CheckToolbar();
        CheckUsualTools();
        CheckPanelSections();
        CheckSidePanels();
        CheckSideTabs();
        CheckSideWindows();
        CheckScreenNames();
        CheckCanvasTools(doc);
        CheckCanvasInput(doc);
        CheckToolChoice();
        CheckSmartHandles();
        CheckFieldDragTool();
        CheckStatusLine(dir);
        CheckRowHover(dir);
        CheckLayerRows(dir);
        CheckTopBar(dir);
        CheckAbout();
        CheckTabs(dir);
        CheckNewCanvas(dir);
        CheckHome(dir);
        CheckHomeFiles(dir);
        CheckControlBar(dir);
        CheckFieldDragWindow();
        CheckKeys(dir);
        CheckShortcuts(dir);
        CheckDialogs(dir);
        CheckThemes(dir);
        CheckCards();
        CheckDpi();
        CheckCanvasLoss();
    }

    static void CheckEditorParts(StudioDocument doc, string dir)
    {
        CheckEditor(doc);
        CheckProjectWindow(dir);
        CheckMainScenario(doc, dir);
        CheckMoveResize(doc);
        CheckPanelActions(doc);
        CheckFieldEditor(doc);
        CheckControlKinds();
        CheckDescriptions();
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

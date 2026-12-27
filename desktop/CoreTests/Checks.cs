using System.IO;
using Extron.Studio.Core;
using Extron.Studio.Export;

// What both test programs share: desktop/CoreTests (the core alone) and desktop/Tests (the full run on Windows).
internal static partial class Program
{
    // 04-013: one build. Checks that need ExporterKit run only where the kit is found; Studio-side checks run everywhere.
    static readonly bool Kit = ExporterKit.Find(out _) is not null;

    // Studio ships SkiaSharp's native library for Windows only, so pictures are compared there. The core's own checks
    // run everywhere: a new check that draws goes behind this flag.
    static readonly bool Draws = OperatingSystem.IsWindows();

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

    static string ReadHome() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));

    static void CheckCore(StudioDocument doc, string dir)
    {
        CheckBoundaries();
        CheckBehavior(doc, dir);
        CheckRestaurant();
        CheckIdentities(doc, dir);
        CheckArrangement(doc, dir);
        CheckScreenMove(doc);
        CheckDocumentModel(doc);
        CheckHistory(doc);
        CheckStorage(doc, dir);
        CheckVersions(dir);
        CheckSgdl(dir);
        CheckHistoryMemory();
        CheckSpeed(dir);
        CheckAgent(dir);
        CheckOperations();
        CheckLayerTools(doc, dir);
        CheckAlignment(doc, dir);
        CheckSpacing(doc, dir);
        CheckSmartSelection();
        CheckWindowPlace();
        CheckPixelText(doc);
        CheckControlBarModel(doc);
        CheckPanelSets();
        CheckPanels(dir);
        CheckStatus(dir);
        CheckCatalog();
        CheckTry();
        CheckShownState();
        CheckLogic(doc);
    }
}

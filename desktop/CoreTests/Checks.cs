using System.IO;
using Editor.Core.Model;

// What both test programs share: desktop/CoreTests (the core alone) and desktop/Tests (the full run on Windows).
internal static partial class Program
{

    // The editor ships SkiaSharp's native library for Windows only, so pictures are compared there. The core's own checks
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

    static string ReadHome() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "home-no-envelope.json"));

    static void CheckCore(Document doc, string dir)
    {
        CheckBoundaries();
        CheckBehavior(doc, dir);
        CheckRestaurant();
        CheckIdentities(doc, dir);
        CheckArrangement(doc, dir);
        CheckScreenMove(doc);
        CheckDocumentModel(doc);
        CheckIntegrations(Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json"))), dir);
        CheckHistory(doc);
        CheckStorage(doc, dir);
        CheckVersions(dir);
        CheckProjectSetup();
        CheckHistoryMemory();
        CheckSpeed(dir);
        CheckAgent(dir);
        CheckOperations();
        CheckLayerTools(doc, dir);
        CheckAlignment(doc, dir);
        CheckSpacing(doc, dir);
        CheckFractions(doc);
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

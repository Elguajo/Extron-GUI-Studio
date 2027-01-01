using System.IO;
using Editor.Core.Model;
using Editor.Windows;

internal static partial class Program
{
    // The run's parts share only the sample, so separate processes can take them at once: build.ps1 does. --list names them,
    // no argument runs them all, one after another.
    private static readonly Dictionary<string, Action<Document, string>> Parts = new()
    {
        ["--smoke"] = (_, dir) => CheckJilo(dir),
        ["--core"] = CheckCore,
        ["--editor"] = (doc, dir) =>
        {
            CheckEditor(doc);
            CheckProjectWindow(dir);
            CheckPackedProject(dir);
            CheckMainScenario(doc, dir);
            CheckMoveResize(doc);
            CheckPanelActions(doc);
            CheckFieldEditor(doc);
            CheckControlKinds();
            CheckDescriptions();
            CheckDialogs(dir);
        },
        ["--canvas"] = (doc, _) =>
        {
            CheckSharedCanvas();
            CheckGroupSelection(doc);
            CheckScreenNames();
            CheckCanvasTools(doc);
            CheckCanvasInput(doc);
            CheckCanvasText();
            CheckCanvasMenu();
            CheckKeyObjectGestures();
            CheckToolChoice();
            CheckSmartHandles();
            CheckOutlineView();
            CheckFieldDragTool();
        },
        ["--arrange"] = (_, _) =>
        {
            CheckAlignKeys();
            CheckSpacingCommands();
            CheckSizeCommands();
            CheckTurnCommands();
            CheckOrderCommands();
            CheckLayerStateCommands();
            CheckArrangePanel();
        },
        ["--toolbar"] = (_, _) => { CheckToolbar(); CheckUsualTools(); CheckPanelSections(); },
        ["--sides"] = (_, _) => { CheckSidePanels(); CheckSideTabs(); CheckSideWindows(); },
        ["--workspaces"] = (_, _) => CheckWorkspaces(),
        ["--lists"] = (_, dir) => { CheckListHeads(dir); CheckRowNames(dir); },
        ["--scroll"] = (_, dir) => CheckScroll(dir),
        ["--status"] = (_, dir) => { CheckStatusLine(dir); CheckRowHover(dir); CheckLayerRows(dir); },
        ["--top"] = (_, dir) => { CheckTopBar(dir); CheckAbout(); CheckWhatsNew(); },
        ["--tabs"] = (_, dir) => { CheckTabs(dir); CheckNewCanvas(dir); },
        ["--home"] = (_, dir) => { CheckHome(dir); CheckHomeFiles(dir); },
        ["--control"] = (_, dir) => { CheckControlBar(dir); CheckFieldDragWindow(); },
        ["--keys"] = (_, dir) => CheckKeys(dir),
        ["--shortcuts"] = (_, dir) => CheckShortcuts(dir),
        ["--theme"] = (_, dir) => { CheckThemes(dir); CheckCards(); },
        ["--dpi"] = (_, _) => { CheckDpi(); CheckCanvasLoss(); },
        ["--names"] = (_, _) => CheckAutomationNames(),
        ["--tips"] = (_, _) => CheckTips(),
        ["--updates"] = (_, dir) => CheckUpdates(dir)
    };

    // An integration's own part, where the edition has one: integrations/<name>/tests.props
    static partial void AddIntegration(Dictionary<string, Action<Document, string>> parts);

    [STAThread]
    static void Main(string[] args)
    {
        AddIntegration(Parts);
        _ = Edition.Name;  // as the program does before its first project: it sets what projects are made with
        if (args is ["--list"]) { Console.WriteLine(string.Join("\n", Parts.Keys)); return; }
        Check(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
            System.Runtime.InteropServices.Architecture.X64, "x64 Windows process");
        if (args.FirstOrDefault(arg => !Parts.ContainsKey(arg)) is { } unknown) throw new ArgumentException($"Unknown part {unknown}. Parts: {string.Join(" ", Parts.Keys)}");
        // The theme stands on the application. This one runs no App and does not end with a window
        _ = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        // Hexadecimal: the search of the home page looks into the path, and a random name with "do" in it finds everything
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"EditorTests-{Guid.NewGuid():N}"));
        // A failed check ends the program here. On its way out it would close the windows, and one with changes asks whether
        // to save them and waits for ever: the reason was seen only after build.ps1 had given up
        AppDomain.CurrentDomain.UnhandledException += (_, failed) =>
        {
            Console.Error.WriteLine($"Unhandled exception. {failed.ExceptionObject}");
            try { dir.Delete(true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }  // a project is still open
            Environment.Exit(1);
        };
        try
        {
            Environment.SetEnvironmentVariable("JILO_SETTINGS", Path.Combine(dir.FullName, "settings.json"));
            foreach (string part in args.Length > 0 ? args : [.. Parts.Keys]) Parts[part](Document.Read(ReadHome()), dir.FullName);
        }
        finally { dir.Delete(true); }
    }
}

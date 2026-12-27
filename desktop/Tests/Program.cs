using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Jilo.Studio.Core;

using Jilo.Studio.Windows;

internal static partial class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        Check(System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture ==
            System.Runtime.InteropServices.Architecture.X64, "x64 Windows process");
        // The theme stands on the application. This one runs no App and does not end with a window
        _ = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        var dir = Directory.CreateTempSubdirectory("StudioTests-");
        try { Run(dir.FullName, args); }
        finally { dir.Delete(true); }
    }

    static void Run(string dir, string[] args)
    {
        Environment.SetEnvironmentVariable("JILO_SETTINGS", Path.Combine(dir, "settings.json"));
        var doc = StudioDocument.Read(ReadHome());
        CheckJilo(dir);
        if (args is ["--smoke"]) return;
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
        CheckScreenNames();
        CheckCanvasTools(doc);
        CheckCanvasInput(doc);
        CheckToolChoice();
        CheckSmartHandles();
        CheckFieldDragTool();
    }
}

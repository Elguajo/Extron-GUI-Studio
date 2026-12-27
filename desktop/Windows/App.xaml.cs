using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Editor.Core.Model;

namespace Editor.Windows;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // One button on the taskbar for an edition, wherever its folder lies
        if (Edition.Current.AppId is { } id) _ = SetCurrentProcessExplicitAppUserModelID(id);
        ProjectFile.EarlierFolder = Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Before jilo-4");
        // A command-line project takes precedence over startup preferences.
        var settings = AppSettings.Current;
        string? file = e.Args.Length > 0 ? e.Args[0]
            : settings.ReopenLast && File.Exists(settings.LastProject) ? settings.LastProject : null;
        new EditorWindow(null).Start(file);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SetCurrentProcessExplicitAppUserModelID(string id);
}

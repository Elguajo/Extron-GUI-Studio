using System.IO;
using System.Windows;

namespace Extron.Studio.Windows;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Extron.Studio.exe [project.json]; without one — the last project if Settings say so, else the Home sample
        var settings = AppSettings.Current;
        string? file = e.Args.Length > 0 && File.Exists(e.Args[0]) ? Path.GetFullPath(e.Args[0])
            : settings.ReopenLast && File.Exists(settings.LastProject) ? settings.LastProject : null;
        var window = file is null ? new EditorWindow() : new EditorWindow(file);
        window.Show();
    }
}

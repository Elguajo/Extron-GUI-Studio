using System.IO;
using System.Windows;

namespace Extron.Studio.Windows;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // A command-line project takes precedence over startup preferences.
        var settings = AppSettings.Current;
        string? file = e.Args.Length > 0 ? e.Args[0]
            : settings.ReopenLast && File.Exists(settings.LastProject) ? settings.LastProject : null;
        new EditorWindow(null).Start(file);
    }
}

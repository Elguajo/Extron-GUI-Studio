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
        string? resume = Environment.GetEnvironmentVariable("EDITOR_RESUME");
        Environment.SetEnvironmentVariable("EDITOR_RESUME", null);
        var window = new EditorWindow(null);
        if (UpdateService.Installed() is { } service) window.SetupUpdates(service);
        if (e.Args.Length == 0 && resume is not null)
        {
            try
            {
                if (System.Text.Json.JsonSerializer.Deserialize<string[]>(resume) is { } files)
                {
                    window.Start(null);
                    foreach (string path in files.Where(File.Exists)) window.TryOpen(path);
                    return;
                }
            }
            catch (System.Text.Json.JsonException) { }
        }
        window.Start(file);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SetCurrentProcessExplicitAppUserModelID(string id);
}

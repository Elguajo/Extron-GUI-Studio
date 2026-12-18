using System.ComponentModel;
using System.IO;
using System.Windows;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Microsoft.Win32;

namespace Extron.Studio.Windows;

public partial class ExportWindow : Window
{
    private bool busy;
    public ExportWindow()
    {
        InitializeComponent();
        SourcePath.Text = Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json");
        RegistryPath.Text = Environment.GetEnvironmentVariable("EXTRON_STUDIO_DONORS") ?? FindLocalRegistry();
        Status.Text = Loc.T("ExportReady");
    }

    private static string FindLocalRegistry()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (!File.Exists(Path.Combine(folder.FullName, "desktop", "Windows", "Studio.Windows.csproj"))) continue;
            var path = Path.GetFullPath(Path.Combine(folder.FullName, "..", "figma-extron-exporter", "samples", "donors.json"));
            if (File.Exists(path)) return path;
        }
        return "";
    }

    private void ChooseSource(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Studio / EXUI|*.json;*.exui" };
        if (dialog.ShowDialog(this) == true) SourcePath.Text = dialog.FileName;
    }

    private void ChooseRegistry(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = Loc.T("RegistryFilter") };
        if (dialog.ShowDialog(this) == true) RegistryPath.Text = dialog.FileName;
    }

    private void SourceChanged(object sender, RoutedEventArgs e)
    {
        if (SavePackage is null) return;
        SavePackage.IsEnabled = SourcePath.Text.Trim().EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        Status.Clear();
    }

    private async void SaveExui(object sender, RoutedEventArgs e) => await SaveAsync(false);
    private async void SaveGdl(object sender, RoutedEventArgs e) => await SaveAsync(true);

    private async Task SaveAsync(bool gdl)
    {
        if (busy) return;
        string source = SourcePath.Text.Trim(), registry = RegistryPath.Text.Trim();
        if (!File.Exists(source) || !(source.EndsWith(".json", StringComparison.OrdinalIgnoreCase)
            || source.EndsWith(".exui", StringComparison.OrdinalIgnoreCase)))
        {
            Status.Text = Loc.T("PickSource");
            return;
        }
        if (gdl && !File.Exists(registry))
        {
            Status.Text = Loc.T("PickRegistry");
            return;
        }
        string ext = gdl ? ".gdl" : ".exui";
        var dialog = new SaveFileDialog
        {
            Filter = gdl ? "GUI Designer|*.gdl" : "EXUI/5|*.exui", DefaultExt = ext,
            FileName = Path.GetFileNameWithoutExtension(source) + ext,
            Title = Loc.T("NewName"), OverwritePrompt = false
        };
        if (dialog.ShowDialog(this) != true) return;
        string output = dialog.FileName;
        try
        {
            busy = true;
            Actions.IsEnabled = Inputs.IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            Status.Text = Loc.T("Exporting");
            Status.Text = await Task.Run(() => Export(source, output, registry, gdl));
        }
        catch (Exception error) { Status.Text = Loc.Format("ExportFailed", error.Message); }
        finally
        {
            busy = false;
            Actions.IsEnabled = Inputs.IsEnabled = true;
            Progress.Visibility = Visibility.Hidden;
        }
    }

    internal static string Export(string source, string output, string registry, bool gdl)
    {
        if (!gdl)
        {
            StudioExporter.ExportExui(StudioDocument.Read(File.ReadAllText(source)), output);
            return Loc.Format("ExuiSaved", output);
        }
        var result = source.EndsWith(".exui", StringComparison.OrdinalIgnoreCase)
            ? StudioExporter.ConvertExui(source, output, registry)
            : StudioExporter.ExportGdl(StudioDocument.Read(File.ReadAllText(source)), output, registry);
        return Loc.Format("GdlSaved", result.Profile, result.Checks, result.Path);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!busy) return;
        e.Cancel = true;
        Status.Text = Loc.T("WaitExport");
    }
}

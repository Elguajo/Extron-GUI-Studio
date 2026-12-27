using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using Extron.Studio.Export;
using Microsoft.Win32;

namespace Extron.Studio;

public partial class ExportWindow : Window
{
    private const double Shadow = 40;  // the card's margin in XAML
    private bool busy;
    private readonly Document? document;
    private readonly string fileName;

    public ExportWindow() : this(null, null) { }

    /// <param name="document">The editor's document: the independent export writes it, not the file (05-001).</param>
    /// <param name="source">Its file, if any: the default file name and the ExporterKit source.</param>
    public ExportWindow(Document? document, string? source)
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => Close();
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        // The owner is known by then. The editor may be as low as 600 px
        SourceInitialized += (_, _) => { if (Owner is { ActualHeight: > 0 } owner) MaxHeight = owner.ActualHeight - 24 + 2 * Shadow; };
        Loaded += (_, _) =>
        {
            if (NativeGdl.IsEnabled) NativeGdl.Focus(); else CloseButton.Focus();
            Dialog.Grow(this, CardScale);
        };
        this.document = document;
        SourcePath.Text = source ?? Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json");
        fileName = BaseName(SourcePath.Text);
        RegistryPath.Text = Environment.GetEnvironmentVariable("EXTRON_STUDIO_DONORS") ?? FindLocalRegistry();
        // The kit path stays for comparison and regressions until stage 09; without the kit it is off and says why.
        bool kit = ExporterKit.Find(out var problem) is not null;
        KitSection.IsEnabled = kit;
        KitNote.Text = kit ? Loc.T("KitNote") : Loc.T("KitMissingNote") + " " + problem;
        var (ready, summary) = Check(document);
        NativeGdl.IsEnabled = ready;
        NativeSummary.Text = summary;
    }

    // Home.json → Home, Audio.studio.json → Audio, Audio.sgdl → Audio
    private static string BaseName(string source)
    {
        var name = Path.GetFileNameWithoutExtension(source);
        return name.EndsWith(".studio", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name;
    }

    /// <summary>Whether the independent export can write <paramref name="document"/>, and what to tell the user.</summary>
    public static (bool Ready, string Text) Check(Document? document)
    {
        if (document is null) return (false, Loc.T("NativeNoDocument"));
        try
        {
            var spec = NativeHomeExport.ToSpec(document);
            int controls = spec.Pages.Sum(page => page.Layers.Count);
            string ready = spec.Pages is [var only] ? Loc.Format("NativeReady", only.Page.Name, controls)
                : Loc.Format("NativeReadyPages", spec.Pages.Count, spec.Pages.First(page => page.Page.Key == spec.StartPage).Page.Name, controls);
            if (NativeHomeExport.Links(document) is { Count: > 0 } links) ready += "\n" + Loc.Format("NativeLinks", links.Count);
            // Switched off, the Offline Page is never on the panel, but its controls are the user's work
            if (document.Behavior is not null && document.Snapshot()["offline"]?["layers"] is { } offline && offline.AsArray().Count > 0) ready += "\n" + Loc.T("NativeOfflineOff");
            var hidden = new EditorSession(document).Screens.SelectMany(screen => screen.Layers).Where(layer => layer.Hidden).Select(layer => layer.Name).ToList();
            if (hidden.Count > 0) ready += "\n" + Loc.Format("NativeHidden", Names(hidden));
            return (true, ready + Rounded(document));
        }
        catch (NativeExportRefusedException refusal) { return (false, Loc.Format("NativeRefused", Explain(refusal))); }
    }

    // The first five, then how many more
    private static string Names(IReadOnlyList<string> all) => string.Join(", ", all.Take(5)) + (all.Count > 5 ? $" + {all.Count - 5}" : "");

    private static string Rounded(Document document) =>
        NativeHomeExport.Rounded(document) is { Count: > 0 } names ? "\n" + Loc.Format("NativeRounded", Names(names)) : "";

    /// <summary>The refusal in the interface language; the English message where no text is known.</summary>
    public static string Explain(NativeExportRefusedException refusal)
    {
        string key = "Refuse." + refusal.Reason;
        if (!Loc.Complete(key)) return refusal.Message;
        var args = refusal.Args.ToArray<object>();
        if (refusal.Reason == "Fixed" && Loc.Complete("Prop." + args[1])) args[1] = Loc.T("Prop." + args[1]);
        return Loc.Format(key, args);
    }

    /// <summary>Writes the GDL without ExporterKit or any other process; refusals leave no file.</summary>
    public static string ExportNative(Document document, string output)
    {
        var result = NativeHomeExport.ExportGdl(document, output);
        string saved = Loc.Format("NativeSaved", result.Controls, result.Path, result.ProjectId);
        var links = NativeHomeExport.Links(document);
        return links.Count == 0 ? saved : saved + "\n\n" + Loc.T("NativeLinkList") + "\n" + string.Join("\n", links.Select(link =>
            Loc.Format(link.Event == ControlEvent.Press ? "NativeLinkPress" : "NativeLinkRelease", link.Page, link.Control, link.ControlId, link.Target)));
    }

    private async void SaveNative(object sender, RoutedEventArgs e)
    {
        if (busy || document is null) return;
        var dialog = new SaveFileDialog
        {
            Filter = "GUI Designer|*.gdl", DefaultExt = ".gdl", FileName = fileName + ".gdl",
            Title = Loc.T("NewName"), OverwritePrompt = false
        };
        if (dialog.ShowDialog(this) != true) return;
        var output = dialog.FileName;
        await Run(() => ExportNative(document, output));
    }

    private async Task Run(Func<string> export)
    {
        try
        {
            busy = true;
            NativeGdl.IsEnabled = KitSection.IsEnabled = false;
            Progress.Visibility = Visibility.Visible;
            Status.Text = Loc.T("Exporting");
            Status.Text = await Task.Run(export);
        }
        catch (NativeExportRefusedException refusal) { Status.Text = Loc.Format("NativeRefused", Explain(refusal)); }
        catch (Exception error) { Status.Text = Loc.Format("ExportFailed", error.Message); }
        finally
        {
            busy = false;
            NativeGdl.IsEnabled = Check(document).Ready;
            KitSection.IsEnabled = ExporterKit.Find(out _) is not null;
            Progress.Visibility = Visibility.Hidden;
        }
    }

    private static string FindLocalRegistry()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (!File.Exists(Path.Combine(folder.FullName, "integrations", "extron", "integration.props"))) continue;
            var path = Path.GetFullPath(Path.Combine(folder.FullName, "..", "figma-extron-exporter", "samples", "donors.json"));
            if (File.Exists(path)) return path;
        }
        return "";
    }

    private void ChooseSource(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Studio / EXUI|*.sgdl;*.json;*.exui" };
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
        SavePackage.IsEnabled = ProjectFile.IsProject(SourcePath.Text.Trim());
        Status.Clear();
    }

    private async void SaveExui(object sender, RoutedEventArgs e) => await SaveAsync(false);
    private async void SaveKitGdl(object sender, RoutedEventArgs e) => await SaveAsync(true);

    private async Task SaveAsync(bool gdl)
    {
        if (busy) return;
        string source = SourcePath.Text.Trim(), registry = RegistryPath.Text.Trim();
        if (!File.Exists(source) || !(ProjectFile.IsProject(source)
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
            FileName = BaseName(source) + (gdl ? "-kit" : "") + ext,
            Title = Loc.T("NewName"), OverwritePrompt = false
        };
        if (dialog.ShowDialog(this) != true) return;
        string output = dialog.FileName;
        await Run(() => Export(source, output, registry, gdl));
    }

    internal static string Export(string source, string output, string registry, bool gdl)
    {
        // A package has whole pixels already
        var project = gdl && source.EndsWith(".exui", StringComparison.OrdinalIgnoreCase) ? null : Document.Read(File.ReadAllText(source));
        if (!gdl)
        {
            StudioExporter.ExportExui(project!, output);
            return Loc.Format("ExuiSaved", output) + Rounded(project!);
        }
        var result = project is null ? StudioExporter.ConvertExui(source, output, registry) : StudioExporter.ExportGdl(project, output, registry);
        return Loc.Format("GdlSaved", result.Profile, result.Checks, result.Path) + (project is null ? "" : Rounded(project));
    }

    // As the app's other cards, it can be moved aside to see the project
    private void CardDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!busy) return;
        e.Cancel = true;
        Status.Text = Loc.T("WaitExport");
    }
}

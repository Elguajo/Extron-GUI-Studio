using System.IO;
using System.Text.Json;

namespace Extron.Studio.Windows;

// The application's own settings, not the project's: kept per user in %LOCALAPPDATA%\Extron GUI Studio\settings.json
// (EXTRON_STUDIO_SETTINGS points elsewhere, for tests). A missing or broken file gives the defaults; a save goes
// through a temporary file, so a crash never leaves half a file.
// X null: the panel is at its own edge. Wide: the arrange panel's two columns. Hidden: the arrange panel alone, too.
public sealed record PanelLayout(bool Folded = false, double? X = null, double? Y = null, bool Wide = false, bool Hidden = false,
    bool Floating = false, Core.DockSide? Side = null);

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public Dictionary<string, PanelLayout> Panels { get; set; } = [];
    public List<string> HiddenTools { get; set; } = [];  // groups taken off the arrange panel in its "…" menu
    public Dictionary<string, List<string>> ControlBar { get; set; } = [];  // the Control Panel's items by mode, once changed
    public bool ControlBarHidden { get; set; }
    public string Language { get; set; } = "en";
    public bool DottedGrid { get; set; } = true;        // PopkaStudio's field: dots 18 px apart
    public bool HoverOutline { get; set; } = true;      // stage.js: a thin frame round the layer under the mouse
    public bool ReopenLast { get; set; }
    public List<string> RecentProjects { get; set; } = [];
    public string? LastProject { get; set; }
    public string AppIcon { get; set; } = AppIcons.Default;

    public static string DefaultPath => Environment.GetEnvironmentVariable("EXTRON_STUDIO_SETTINGS") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Extron GUI Studio", "settings.json");

    private static AppSettings? current;
    public static AppSettings Current => current ??= Load(DefaultPath);

    public static AppSettings Load(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
            settings.RecentProjects ??= [];
            settings.Panels ??= [];
            settings.HiddenTools ??= [];
            settings.ControlBar ??= [];
            if (!Loc.Languages.Contains(settings.Language)) settings.Language = "en";
            if (!AppIcons.IsSupported(settings.AppIcon)) settings.AppIcon = AppIcons.Default;
            return settings;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new AppSettings();
        }
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Options));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Settings are a convenience: a read-only profile keeps them for this run only.
        }
    }
}

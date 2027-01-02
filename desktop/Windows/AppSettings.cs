using System.IO;
using System.Text.Json;
using Editor.Core.Panels;

namespace Editor.Windows;

// The application's own settings, not the project's: kept per user in %LOCALAPPDATA%\<the edition's dataFolder>\settings.json
// (JILO_SETTINGS points elsewhere, for tests). A missing or broken file gives the defaults; a save goes
// through a temporary file, so a crash never leaves half a file.
// X null: the panel is at its own edge. Width null: a side panel's usual one. Wide: the toolbar's two columns. Hidden: the toolbar alone, too.
// Own: a side panel is in its own window; Place: where that window is or was last.
public sealed record PanelLayout(bool Folded = false, double? X = null, double? Y = null, bool Wide = false, bool Hidden = false,
    bool Floating = false, DockSide? Side = null, double? Width = null,
    bool Own = false, WindowPlace? Place = null);

public sealed class AppSettings
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public Dictionary<string, PanelLayout> Panels { get; set; } = [];
    public string? SideTab { get; set; }  // the side panels share one place as tabs: the one in front. null: each has its own
    public Workspaces Workspaces { get; set; } = new();  // the arrangements by name; Panels and its neighbours are the one in use
    public bool ScreensFolded { get; set; }  // the lists of the left panel, folded to their heads
    public bool LayersFolded { get; set; }
    public List<string>? Toolbar { get; set; }  // the vertical toolbar's tools, once changed
    public List<string> HiddenTools { get; set; } = [];  // up to 0.3.4: groups taken off it; read into Toolbar
    public List<string> SectionOrder { get; set; } = [];  // the properties panel's sections, once moved
    public List<string> SectionsHidden { get; set; } = [];
    public Dictionary<string, List<string>> ControlBar { get; set; } = [];  // the Control Panel's items by mode, once changed
    public bool ControlBarHidden { get; set; }
    public Dictionary<string, List<string>> Keys { get; set; } = [];  // the user's own keys by command, only what was chosen (Keymap)
    public bool OwnKeys { get; set; } = true;  // off: they wait and the usual keys work
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = Windows.Theme.Default;  // of the editor, not of the project
    public bool DottedGrid { get; set; } = true;        // PopkaStudio's field: dots 18 px apart
    public bool HoverOutline { get; set; } = true;      // stage.js: a thin frame round the layer under the mouse
    public bool KeyByClick { get; set; }               // a click on one of several selected layers makes it the key object, as in Illustrator
    public bool OutlineHidden { get; set; }            // the outline view shows hidden layers too
    public bool OutlineBounds { get; set; }            // and the place of a layer whose form is another one
    public bool LayerNumbers { get; set; } = true;      // the number of a control beside its name in the list, where the program gives one
    public bool ToolNotes { get; set; }                // a tooltip says what a tool does, not only its name and key
    public bool ReopenLast { get; set; }
    public List<string> RecentProjects { get; set; } = [];
    public List<string> StarredProjects { get; set; } = [];
    public string HomeSort { get; set; } = nameof(Core.Panels.HomeSort.Opened);
    public bool HomeList { get; set; }  // the home page's files as lines, not cards
    public string? LastProject { get; set; }
    public string AppIcon { get; set; } = AppIcons.Default;

    public static string DefaultPath => Environment.GetEnvironmentVariable("JILO_SETTINGS") is { Length: > 0 } custom
        ? custom
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Edition.Current.DataFolder, "settings.json");

    private static AppSettings? current;
    public static AppSettings Current => current ??= Load(DefaultPath);

    public static AppSettings Load(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path)) ?? new AppSettings();
            settings.RecentProjects ??= [];
            settings.StarredProjects ??= [];
            settings.Panels ??= [];
            if (!Enum.GetNames<Core.Panels.HomeSort>().Contains(settings.HomeSort)) settings.HomeSort = nameof(Core.Panels.HomeSort.Opened);
            if (settings.SideTab is not ("LeftPanel" or "RightPanel")) settings.SideTab = null;
            if (settings.HiddenTools is { Count: > 0 } hidden) settings.Toolbar ??= [.. new[] { "GroupAlignX", "GroupAlignY", "GroupSpace", "GroupOrder" }.Except(hidden)];
            settings.HiddenTools = [];
            settings.SectionOrder ??= [];
            settings.SectionsHidden ??= [];
            settings.ControlBar ??= [];
            settings.Keys ??= [];
            (settings.Workspaces ??= new()).Mend();
            if (!Loc.Languages.Contains(settings.Language)) settings.Language = "en";
            if (!Windows.Theme.Names.Contains(settings.Theme)) settings.Theme = Windows.Theme.Default;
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

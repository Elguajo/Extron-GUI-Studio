using System.IO;
using Editor.Core;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

internal static partial class Program
{
    static void CheckJilo(string dir)
    {
        var home = new EditorWindow(null);
        Check(home.Title == Edition.Name && home.WelcomeOpen, "Jilo Home");
        Check(!home.MainMenu.All().Any(x => x.Command.Id == "ExportCommand"), "no vendor export");
        Check(!Document.Presets.Keys.Any(key => key.StartsWith("tlp-")), "neutral sizes");
        home.NewProject("wide");
        Check(home.Session.Size == new CanvasSize(1920,1080), "device-free full HD preset");
        home.Close();
        CheckEditionConfig();
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Samples")))
        {
            var w = new EditorWindow(file);
            w.Measure(new System.Windows.Size(1280,800));
            var s = w.Session;
            string original = s.Document.Serialize();
            Check(w.CommandOf("LogicCommand").Run() && s.Mode == EditorMode.Logic, "Logic " + file);
            Check(w.CommandOf("TryCommand").Run() && s.Trying, "Try");
            Check(w.CommandOf("TryCommand").Run() && !s.Trying && s.Mode == EditorMode.Logic, "return to Logic");
            Check(w.CommandOf("DesignCommand").Run() && s.Mode == EditorMode.Design && original == s.Document.Serialize(), "Design unchanged");
            string path = Path.Combine(dir, Path.GetFileName(file) + ".jilo");
            using (ProjectFile.Create(path, s.Document)) { }
            using (var copy = ProjectFile.Open(path))
                Check(copy.Saved.Serialize() == original, "Jilo copy and reopen " + file);
            w.Close();
        }
    }

    // An edition is its folder alone: what the file may say, and that its own canvas sizes stay readable everywhere
    static void CheckEditionConfig()
    {
        const string text = """
            { "name": "Test Edition", "channel": "Beta", "executable": "Test", "appId": "Jilo.Test", "dataFolder": "Test",
              "links": { "site": "https://example.test/", "repository": "https://example.test/r", "issues": "https://example.test/i", "license": "https://example.test/l" },
              "presets": [{ "key": "wall-900", "label": "Wall 900", "width": 900, "height": 600 }], "integrations": [] }
            """;
        var refused = new[] { ("\"Test Edition\"", "\"\""), ("https://example.test/i", "file:///c:/"), ("wall-900", "wide"), ("\"width\": 900", "\"width\": 0"), ("\"integrations\": []", "\"integrations\": [\"gdl\"]"), ("\"channel\"", "\"chanel\"") }
            .Where(change => { Check(text.Contains(change.Item1), "edition: the example has " + change.Item1); return Refused(text.Replace(change.Item1, change.Item2)); }).ToList();
        Check(refused.Count == 6, $"edition: a name, links, preset keys and sizes, integrations and unknown fields are checked ({refused.Count})");

        var built = Edition.Current;
        Edition.Current = Product.Read(text);
        try
        {
            var window = new EditorWindow(null);
            var ids = window.HomePanelMenu().Items.Cast<System.Windows.Controls.MenuItem>().Select(item => (string)item.Header).ToList();
            Check(window.Title == "Test Edition · Beta" && ids.Contains("Wall 900"), "edition: its name in the window, its canvas size on the home page");
            window.NewProject("wall-900");
            var session = window.Session;
            Check(session.Size == new CanvasSize(900, 600) && session.Document.Preset is null && session.Document.Serialize().Contains("\"jilo/3\"") && Edition.PresetOf(session.Document) == "wall-900",
                "edition: its own size is written into the project, not its key");
            window.TakePreset("wall-900");
            Check(session.Screens.Count == 2, "edition: the size taken again adds a page, as a general one");
            session.SetCanvasSize(new(901, 600));
            window.TakePreset("wall-900");
            Check(session.Size.Width == 900 && session.Undo() && session.Size.Width == 901, "edition: another canvas takes the size over, one step back");
            string saved = session.Document.Serialize();
            Edition.Current = built;
            Check(Document.Read(saved).Serialize() == saved && Edition.PresetOf(Document.Read(saved)) is null, "edition: any other edition opens the project");
            session.Undo();
            window.Close();
        }
        finally { Edition.Current = built; }

        static bool Refused(string json)
        {
            try { Product.Read(json); return false; }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException or InvalidDataException or InvalidOperationException) { return true; }
        }
    }
}

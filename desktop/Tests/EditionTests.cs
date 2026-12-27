using System.IO;
using Editor;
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
        Check(Edition.Current.Integrations.Count > 0 || !home.MainMenu.All().Any(x => x.Command.Id == "ExportCommand"), "no vendor export");
        Check(Edition.Current.Integrations.Count > 0 || !Document.Presets.Keys.Any(key => key.StartsWith("tlp-")), "neutral sizes");
        Check(!Edition.Current.GeneralPresets || Document.Presets["wide"] == new CanvasSize(1920,1080), "device-free full HD preset");
        foreach (var (key, size) in Edition.Presets)
        {
            var made = new EditorWindow(null);
            made.NewProject(key);
            Check(made.Session.Size == size && made.Session.Document.Preset == key, "a new project of every size: " + key);
            made.Close();
        }
        home.Close();
        if (Edition.Current.Integrations.Count == 0) CheckEditionConfig();  // looks at other editions, so once is enough
        foreach (string file in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Samples")))
        {
            var w = new EditorWindow(file);
            w.Measure(new System.Windows.Size(1280,800));
            var s = w.Session;
            string original = s.Document.Serialize();
            // An edition's examples hold what its elements need: every number, or none where it has no rules
            var rules = ProjectSetup.Current;
            ProjectSetup.Current = rules with { Numbers = [] };
            string held = ProjectFile.Peek(file).Serialize();
            ProjectSetup.Current = rules;
            Check(held == original && (rules.Numbers.Count > 0) == held.Contains("\"ids\""), "the example has the numbers of its edition " + file);
            Check(w.CommandOf("LogicCommand").Run() && s.Mode == EditorMode.Logic, "Logic " + file);
            Check(w.CommandOf("TryCommand").Run() && s.Trying, "Try");
            Check(w.CommandOf("TryCommand").Run() && !s.Trying && s.Mode == EditorMode.Logic, "return to Logic");
            Check(w.CommandOf("DesignCommand").Run() && s.Mode == EditorMode.Design && original == s.Document.Serialize(), "Design unchanged");
            byte[] source = File.ReadAllBytes(file);
            string path = EditorWindow.TargetName(Path.Combine(dir, Path.GetFileName(file)), json: false);
            w.SaveProject(path);
            Check(Path.GetExtension(path) == Edition.Current.Extension && w.ProjectPath == path, "copy uses the edition's extension");
            w.Close();
            var copy = new EditorWindow(path);
            Check(copy.Session.Document.Serialize() == original && File.ReadAllBytes(file).SequenceEqual(source), "copy and reopen " + file);
            copy.Close();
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
            Check(session.Size == new CanvasSize(900, 600) && session.Document.Snapshot()["canvas"]!.ToJsonString() == """{"width":900,"height":600,"preset":"wall-900"}""" && Edition.PresetOf(session.Document) == "wall-900",
                "edition: its own preset is written into the project with its size");
            window.TakePreset("wall-900");
            Check(session.Screens.Count == 2, "edition: the size taken again adds a page, as a general one");
            string saved = session.Document.Serialize();
            Edition.Current = built;
            Check(Document.Read(saved).Serialize() == saved && Document.Read(saved).Preset == "wall-900" && Edition.PresetOf(Document.Read(saved)) is null, "edition: any other edition opens the project and leaves the preset in it");
            Edition.Current = Product.Read(text);
            session.Undo();
            session.Undo();
            window.Close();
            var drawn = new EditorWindow(null);
            drawn.Session.ChooseCanvas(new(901, 600), "Drawn");
            drawn.TakePreset("wall-900");
            Check(drawn.Session.Size.Width == 900 && drawn.Session.Undo() && drawn.Session.Size.Width == 901, "edition: another canvas takes the preset over, one step back");
            drawn.Session.Undo();
            drawn.Close();
        }
        finally { Edition.Current = built; }
        CheckIntegration(text);

        static bool Refused(string json)
        {
            var before = Edition.Current;
            try { Edition.Current = Product.Read(json); Edition.Current = before; return false; }
            catch (Exception ex) when (ex is System.Text.Json.JsonException or ArgumentException or InvalidDataException or InvalidOperationException) { return true; }
        }
    }

    sealed class ProbeIntegration : IIntegration
    {
        public string Name => "probe";
        public EditorWindow? Ran { get; private set; }
        public IReadOnlyDictionary<string, (string En, string Ru)> Texts { get; } = new Dictionary<string, (string, string)>();
        public IEnumerable<Command> Commands(EditorWindow window) =>
            [new Command("ExportCommand", () => Ran = window, () => !window.WelcomeOpen, new Shortcut(System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt)) { Name = () => "Export the probe" }];
    }

    // The place a device maker's format has in the editor: its command, and the numbers it needs, shown and set by hand
    static void CheckIntegration(string text)
    {
        var built = Edition.Current;
        var probe = new ProbeIntegration();
        string with = text.Replace("\"integrations\": []", """
            "integrations": ["probe"], "extension": ".sgdl", "generalPresets": false, "specialScreen": { "id": "AwayPage", "name": "Away Page", "meaning": "Whether it is shown." },
            "numbers": [{ "integration": "probe", "name": "join", "kinds": ["button"], "label": "Join", "editable": true }, { "integration": "probe", "name": "place", "kinds": ["page", "layer"], "label": "Place" }]
            """);
        foreach (var (from, to) in new[] { (".sgdl", ".exe"), ("\"integration\": \"probe\", \"name\": \"join\"", "\"integration\": \"other\", \"name\": \"join\""), ("\"Join\"", "\" \""), ("\"AwayPage\"", "\"away 1\""), ("\"Away Page\"", "\" \"") })
        {
            Check(with.Contains(from), "integration: the example has " + from);
            try { Product.Read(with.Replace(from, to)); }
            catch (System.Text.Json.JsonException) { continue; }
            Check(false, "integration: the edition refuses " + to);
        }
        try { Edition.Current = Product.Read(with); Check(false, "integration: one that is not built in is refused"); }
        catch (System.Text.Json.JsonException) { Check(Edition.Current == built, "integration: one that is not built in is refused"); }

        Integration.All.Add("probe", probe);
        try
        {
            Edition.Current = Product.Read(with);
            var window = new EditorWindow(null);
            window.Measure(new System.Windows.Size(1280, 800));
            var export = window.CommandOf("ExportCommand");
            Check(!export.Can && window.MainMenu.Entries()[2] == export && window.HomePanelMenu().Items.Count == 3, "integration: its command stands in the menu, the edition offers its own canvas only");
            window.NewProject("wall-900");
            var session = window.Session;
            Check(window.EditKey(System.Windows.Input.Key.E, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Alt) && probe.Ran == window && window.ProjectPath.EndsWith(".sgdl"), "integration: its key runs it, a new project has the edition's ending");

            var away = window.CommandOf("AwayPage");
            bool on = away.Run() && away.On!() && session.Screens[^1] is { Kind: ScreenKind.Special, Name: "Away Page" };
            var said = Inspector.ScreenDesign(session, session.Screens[0], "").SelectMany(section => section.Rows).OfType<FieldPair>();
            Check(on && PanelItems.IconOf(Editor.Core.Panels.ControlBar.CommandPrefix + "AwayPage") == "IconSpecial" && said.Any(row => row.LeftKey == "Away Page") && session.Undo(),
                "integration: the special screen has the name the edition gives, in the menu and in the inspector");
            string button = session.AddLayer("button", new(10, 10, 200, 80))!;
            session.Select(button);
            var layer = session.Layer(button)!;
            var sections = Inspector.Design(layer);
            var join = sections.Single(section => section.Key == "Ids").Rows.OfType<FieldPair>().Single();
            var place = sections.Single(section => section.Key == "ObjectId").Rows.OfType<FieldPair>().Single();
            Check(join is { LeftKey: "Join", LeftValue: "1", LeftProperty: "integrations.probe.ids.join" } && place is { LeftName: "Place", LeftValue: "2", LeftProperty: null }, "integration: a number a person sets is a field, the other one is only read");
            Check(Inspector.Code(layer)[0].Rows.OfType<ValueRow>().Select(row => row.Key).SequenceEqual(["Join", "Place", "key"]), "integration: the numbers come first in the code");
            session.EditProperty(button, join.LeftProperty!, "77");
            window.ShowPalette(true);
            window.SearchCommand("77");
            Check(session.Layer(button)!.Data["integrations"]!["probe"]!["ids"]!["join"]!.GetValue<int>() == 77 && window.FoundCommands.Any(found => found.Keys == "ID 77"), "integration: the number is set and found by the search");
            window.ShowPalette(false);
            while (session.Undo()) { }
            window.Close();
        }
        finally { (Edition.Current, _) = (built, Integration.All.Remove("probe")); }
    }
}

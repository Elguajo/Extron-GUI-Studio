using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// What an edition makes its projects with (ProjectSetup), and that a project keeps it in every other one
internal static partial class Program
{
    // A project with numbers it must not have opens as it is, and both the window and the agent name them (05-112)
    static void CheckWrongNumbers(Document studio)
    {
        const string control = "integrations.extron.ids.controlId", item = "integrations.extron.ids.objectId";
        var usual = ProjectSetup.Current;
        ProjectSetup.Current = usual with
        {
            Numbers =
            [
                new("extron", "controlId", ["button", "slider"], "Control ID", true, new Dictionary<string, int> { ["layer"] = 65535 }),
                new("extron", "objectId", ["page", "layer"], "Object ID", Largest: new Dictionary<string, int> { ["page"] = 65534 })
            ]
        };
        try
        {
            var built = studio.AddLayer("home", "button", new PixelRect(0, 0, 100, 50));
            var data = built.Document.AddLayer("home", "button", new PixelRect(0, 60, 100, 50)).Document.WithOfflinePage(true).Snapshot();
            var home = data["pages"]![0]!;
            JsonNode Ids(JsonNode element) => element["integrations"]!["extron"]!["ids"]!;
            var (first, second, third) = (home["layers"]![0]!, home["layers"]![1]!, home["layers"]![2]!);
            Ids(second)["controlId"] = Ids(first)["controlId"]!.DeepClone();
            Ids(third)["controlId"] = 70000;
            Ids(third)["objectId"] = 70000;               // a control's may be as large
            Ids(home["page"]!)["objectId"] = 0;
            Ids(data["offline"]!["page"]!)["objectId"] = 65535;  // the Offline Page's own
            second["integrations"]!["acme"] = JsonNode.Parse("""{"ids":{"join":7,"tag":"left"}}""");
            third["integrations"]!["acme"] = JsonNode.Parse("""{"ids":{"join":7,"tag":"left"}}""");
            string file = Envelope(data);
            var wrong = Document.Read(file);
            string a = (string)first["key"]!, b = (string)second["key"]!, c = (string)third["key"]!, taken = Ids(first)["controlId"]!.ToJsonString();
            Check(wrong.WrongNumbers().SequenceEqual([new("home", null, item, "Object ID", "0", false), new("home", a, control, "Control ID", taken, true), new("home", b, control, "Control ID", taken, true),
                new("home", b, "integrations.acme.ids.join", "join", "7", true), new("home", c, control, "Control ID", "70000", false), new("home", c, "integrations.acme.ids.join", "join", "7", true)]) &&
                wrong.Serialize() == file, "wrong numbers: used twice, zero and too large are named, a large one the format takes is not, and the project stays as it was");

            var session = new EditorSession(wrong);
            var told = EditorCommands.Check(wrong).Where(issue => ((string?)issue!["field"])?.StartsWith("integrations.") == true).ToList();
            var shown = new StatusModel(session).Read().Problems.Where(problem => problem.Kind is ProblemKind.NumberTaken or ProblemKind.NumberWrong).ToList();
            Check(told.Count == 6 && told.All(issue => (string)issue!["severity"]! == "warning") && told.Select(issue => (string?)issue!["layer"] ?? (string)issue["screen"]!).SequenceEqual(shown.Select(problem => problem.Layer ?? problem.Screen)) &&
                shown[1] is { Error: false, Kind: ProblemKind.NumberTaken } seen && seen.Number == "Control ID " + taken && shown[4] is { Kind: ProblemKind.NumberWrong, Number: "Control ID 70000" }, "wrong numbers: the window and the agent name the same elements");

            // By hand, one at a time
            session.EditProperty(b, control, "9001");
            session.EditProperty(c, control, "9002");
            Check(session.Document.WrongNumbers().Count(one => one.Path == control) == 0 && new StatusModel(session).Read().Problems.Count(problem => problem.Field == control) == 0, "wrong numbers: a person sets others and the warning goes");

            // A copy is a new element: it gets numbers of its own. One cut and put back keeps them.
            var copies = wrong.DuplicateLayers([c]);
            var copied = copies.Document.WrongNumbers().Where(one => one.Layer == copies.Keys[0]).ToList();
            var clip = wrong.TakeLayers([c], "");
            Check(copied.Count == 0 && wrong.DeleteLayers([c]).PasteLayers(clip, ["home"]).Document.WrongNumbers().Any(one => one.Value == "70000"), "wrong numbers: a copy gets good ones, a layer cut and put back keeps its own");
        }
        finally { ProjectSetup.Current = usual; }
        Check(studio.WrongNumbers().Count == 0 && Document.Create("wide", "Plain").WrongNumbers().Count == 0, "wrong numbers: none in a usual project");
    }

    static void CheckProjectSetup()
    {
        string samples = Path.Combine(AppContext.BaseDirectory, "Versions");
        var studio = Document.Read(File.ReadAllText(Path.Combine(samples, "audio-studio-2.json")));
        const string numbers = """{"extron":{"numbers":{"objectId":["page","layer"],"controlId":["button","slider"]}}}""";
        Check(studio.Preset == "tlp-pro-1025m" && studio.Size == new CanvasSize(1280, 800) && studio.Snapshot()["canvas"]!.ToJsonString() == """{"width":1280,"height":800,"preset":"tlp-pro-1025m"}""" &&
            studio.Snapshot()["integrations"]!.ToJsonString() == numbers && studio.Serialize().StartsWith("""{"schema":"jilo/4",""") && Document.Read(studio.Serialize()).Serialize() == studio.Serialize(),
            "a Studio project opens with its touch panel, and says itself which numbers its elements have");

        // The numbers go on here as they did there
        var button = studio.AddLayer("home", "button", new PixelRect(0, 0, 100, 50));
        var label = button.Document.AddLayer("home", "label", new PixelRect(0, 60, 100, 50));
        var page = label.Document.AddPage("More");
        var layers = page.Document.Snapshot()["pages"]![0]!["layers"]!.AsArray();
        Check(layers[1]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":1,"controlId":1}}}""" && layers[2]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":2}}}""" &&
            page.Document.Snapshot()["pages"]![2]!["page"]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":3}}}""" && Unique(page.Document), "new elements of a Studio project get the next numbers, each kind its own");
        const string path = "integrations.extron.ids.controlId";
        var set = button.Document.WithProperty(button.Key, path, " 9000 ");
        Check(set.Snapshot()["pages"]![0]!["layers"]![1]!["integrations"]!["extron"]!["ids"]!["controlId"]!.GetValue<int>() == 9000, "a number is set by hand");
        foreach (var (value, why) in new[] { ("8101", "one that is taken"), ("0", "zero"), ("65536", "one too large"), ("1.5", "a fraction"), ("", "nothing") })
            Reject(() => button.Document.WithProperty(button.Key, path, value), "a number by hand: " + why);
        Reject(() => label.Document.WithProperty(label.Key, path, "9000"), "a number a label does not have");
        foreach (var (op, key) in new[] { ("setProperty", "layer"), ("setScreenProperty", "screen") })
            Reject(() => EditorCommands.ApplyAll(studio, new JsonArray(new JsonObject { ["op"] = op, [key] = key == "layer" ? "open-audio" : "home", ["field"] = "integrations.extron.ids.objectId", ["value"] = "7" })), "an agent sets no numbers: " + op);

        // The Offline Page made and switched off again leaves nothing, although it got a number
        Check(studio.WithOfflinePage(true).Snapshot()["offline"]!["page"]!["integrations"] is not null && studio.WithOfflinePage(true).WithOfflinePage(false).Serialize() == studio.Serialize(), "Offline Page: with a number, it still leaves nothing when it is off");

        // Two numbers of one kind are found whoever's they are, on the Offline Page as well
        var twice = studio.WithOfflinePage(true).Snapshot();
        foreach (var (place, id) in new[] { (twice["pages"]![0]!["page"]!, 5), (twice["offline"]!["page"]!, 6) })
            place["integrations"]!["acme"] = JsonNode.Parse($$$"""{"ids":{"join":{{{id}}}}}""");
        bool apart = Unique(Document.Read(Envelope(twice)));
        twice["offline"]!["page"]!["integrations"]!["acme"]!["ids"]!["join"] = 5;
        Check(apart && !Unique(Document.Read(Envelope(twice))), "numbers used twice are found for any integration");

        // Every number up to the last one is given
        var full = new Integrations.Numbers(Enumerable.Range(1, 65534).Select(id => new JsonObject { ["integrations"] = new JsonObject { ["acme"] = new JsonObject { ["ids"] = new JsonObject { ["join"] = id } } } }));
        var rule = new NumberRule("acme", "join", ["button"]);
        var final = new JsonObject { ["kind"] = "button" };
        full.Make(final, [rule]);
        Check(final["integrations"]!["acme"]!["ids"]!["join"]!.GetValue<int>() == 65535, "the last free number is given");
        Reject(() => full.Make(new JsonObject { ["kind"] = "button" }, [rule]), "a number when all are taken");

        CheckWrongNumbers(studio);

        // From a project without numbers, and back into one
        var plain = Document.Create("wide", "Plain");
        var bare = plain.AddLayer("page-1", "button", new PixelRect(0, 0, 100, 50));
        var pasted = studio.PasteLayers(bare.Document.TakeLayers([bare.Key], ""), ["home"]);
        var given = pasted.Document.Snapshot()["pages"]![0]!["layers"]!.AsArray()[^1]!;
        Check(given["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":1,"controlId":1}}}""" && Unique(pasted.Document), "a control from a project without numbers gets them where they are needed");
        Check(plain.Snapshot()["integrations"] is null && bare.Document.Snapshot()["pages"]![0]!["layers"]![0]!["integrations"] is null, "without a setup a project has no numbers");
        var taken = JsonNode.Parse(File.ReadAllText(Path.Combine(samples, "audio-studio-2.json")))!["document"]!["pages"]![0]!["layers"]![0]!.DeepClone();
        string clip = new JsonObject { ["schema"] = "extron-studio/layers-1", ["origin"] = "", ["screen"] = "home", ["layers"] = new JsonArray(taken), ["links"] = new JsonArray() }.ToJsonString();
        var fromStudio = studio.PasteLayers(LayerClip.Read(clip)!, ["home"]).Document;
        Check(Unique(fromStudio) && fromStudio.Snapshot()["pages"]![0]!["layers"]!.AsArray()[^1]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":102,"controlId":8102}}}""" &&
            LayerClip.Read(clip.Replace("extron-studio/", "other/")) is null, "layers copied in an earlier Studio are pasted, those of another program are not");

        // An edition with presets and numbers of its own
        var usual = ProjectSetup.Current;
        ProjectSetup.Current = new()
        {
            Extension = ".sgdl", Presets = new Dictionary<string, CanvasSize> { ["wall"] = new(900, 600), ["landscape"] = new(1280, 800) },
            Numbers = [new("acme", "join", ["button"], "Join", Editable: true), new("acme", "place", ["page", "layer"], "Place")]
        };
        try
        {
            Check(ProjectFile.Extension == ".sgdl" && EditorSession.Empty().Size == new CanvasSize(900, 600), "setup: its files' ending, its first preset for an empty window");
            string said = "";
            try { new Editor.Core.Agent.AgentWorkspace(Path.GetTempPath()).Resolve("room.gdl"); }
            catch (InvalidOperationException ex) { said = ex.Message; }
            Check(said.Contains("room.sgdl") && !said.Contains(".jilo"), "setup: an agent is told the ending of this edition's files");
            var made = Document.Create("wall", "Room");
            var one = made.AddLayer("page-1", "button", new PixelRect(0, 0, 100, 50)).Document;
            Check(made.Preset == "wall" && one.Snapshot()["pages"]![0]!["layers"]![0]!["integrations"]!.ToJsonString() == """{"acme":{"ids":{"join":1,"place":2}}}""" && Document.Create("landscape", "Room").Snapshot()["profile"]?.ToString() == "landscape",
                "setup: a new project has the preset by its key and size, and the numbers");
            var seen = Editor.Core.Agent.EditorCommands.Overview(one)["screens"]![0]!;
            Check(seen["integrations"]!.ToJsonString() == """{"acme":{"ids":{"place":1}}}""" && seen["layers"]![0]!["integrations"]!.ToJsonString() == """{"acme":{"ids":{"join":1,"place":2}}}""",
                "setup: an agent sees the numbers of pages and layers");
            var opened = Document.Read(bare.Document.Serialize());
            Check(opened.Snapshot()["pages"]![0]!["layers"]![0]!["integrations"]!.ToJsonString() == """{"acme":{"ids":{"join":1,"place":2}}}""" && opened.Preset == "wide" && opened.Serialize() == Document.Read(bare.Document.Serialize()).Serialize(),
                "setup: a project from a program without numbers gets them as it opens, the same ones every time");
            var both = Document.Read(studio.Serialize()).AddLayer("home", "button", new PixelRect(0, 0, 9, 9)).Document.Snapshot()["pages"]![0]!["layers"]![1]!["integrations"]!.ToJsonString();
            // Two pages, a popup and its three buttons have taken 1 to 3 and 1 to 6
            Check(both == """{"extron":{"ids":{"objectId":1,"controlId":1}},"acme":{"ids":{"join":4,"place":7}}}""", "setup: a project of another edition keeps its own rules and gets these too");
            Check(PanelSections.All.Contains(PanelSections.Ids) && PanelSections.All.Contains(PanelSections.ObjectId) && !PanelSections.Usual.Contains(PanelSections.ObjectId) && ControlBar.Sections(EditorMode.Design).Contains("id") &&
                !ControlBar.Usual(EditorMode.Design).Contains("id") && ControlBar.Usual(EditorMode.Logic)[^1] == "ids", "setup: the panels have a place for the numbers");
            string text = one.Serialize();
            ProjectSetup.Current = usual;
            var elsewhere = Document.Read(text);
            Check(elsewhere.Serialize() == text && elsewhere.Preset == "wall" && elsewhere.Size == new CanvasSize(900, 600) && Unique(elsewhere.AddLayer("page-1", "button", new PixelRect(0, 0, 9, 9)).Document), "setup: every other edition opens the project and goes on the same way");
            Reject(() => elsewhere.WithCanvasSize(new(10, 10)), "a size over the preset of another edition");
        }
        finally { ProjectSetup.Current = usual; }

        foreach (var (rules, why) in new[] { ("""{"objectId":"page"}""", "not a list"), ("""{"objectId":[7]}""", "not a kind"), ("""{"":["page"]}""", "no name"), ("[]", "no names") })
            Reject(() => Document.Read(studio.Serialize().Replace("""{"objectId":["page","layer"],"controlId":["button","slider"]}""", rules)), "rules of numbers: " + why);
        Check(!PanelSections.All.Contains(PanelSections.Ids) && !ControlBar.Usual(EditorMode.Logic).Contains("ids"), "without numbers the panels have no place for them");
    }
}

using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

// What an edition makes its projects with (ProjectSetup), and what a project keeps of it in every other one
internal static partial class Program
{
    // The numbers of Extron GUI Studio, whose projects are among the samples
    static readonly NumberRule[] StudioNumbers =
    [
        new("extron", "controlId", ["button", "slider"], "Control ID", true, new Dictionary<string, int> { ["layer"] = 65535 }),
        new("extron", "objectId", ["page", "layer"], "Object ID", Largest: new Dictionary<string, int> { ["page"] = 65534 })
    ];

    // A project with numbers it must not have opens as it is, and both the window and the agent name them (05-112)
    static void CheckWrongNumbers(Document studio)
    {
        const string control = "integrations.extron.ids.controlId", item = "integrations.extron.ids.objectId";
        var usual = ProjectSetup.Current;
        ProjectSetup.Current = usual with { Numbers = StudioNumbers };
        try
        {
            var built = studio.AddLayer("home", "button", new PixelRect(0, 0, 100, 50));
            var data = built.Document.AddLayer("home", "button", new PixelRect(0, 60, 100, 50)).Document.WithSpecialScreen(true).Snapshot();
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

            // The window's list is not read again for an arrow key (05-019), and is for every other edit
            var kept = new StatusModel(session);
            string Told() => string.Join("; ", kept.Read().Problems.Where(problem => problem.Number is not null).Select(problem => problem.Layer + problem.Number));
            string Fresh() => string.Join("; ", new StatusModel(session).Read().Problems.Where(problem => problem.Number is not null).Select(problem => problem.Layer + problem.Number));
            string six = Told();
            session.Select(c);
            session.Nudge(5, 0);
            bool moves = Told() == six && Fresh() == six;
            session.DeleteSelection();
            bool gone = Told() != six && Told() == Fresh();
            Check(moves && gone && session.Undo() && Told() == six && session.Undo() && Told() == six, "wrong numbers: kept while a layer moves, read again after a deletion and its undo");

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
        Check(studio.Preset == "tlp-pro-1025m" && studio.Size == new CanvasSize(1280, 800) && studio.Snapshot()["canvas"]!.ToJsonString() == """{"width":1280,"height":800,"preset":"tlp-pro-1025m"}""" &&
            studio.Snapshot()["integrations"] is null && studio.Serialize().StartsWith("""{"schema":"jilo/4",""") && Document.Read(studio.Serialize()).Serialize() == studio.Serialize(),
            "a Studio project opens with its touch panel, and nothing in it says which numbers new elements get");
        CheckOwnerOfRules(studio);

        // A program with these numbers goes on with them
        var usual = ProjectSetup.Current;
        ProjectSetup.Current = usual with { Numbers = StudioNumbers };
        try { CheckStudioNumbers(studio, samples); }
        finally { ProjectSetup.Current = usual; }

        CheckWrongNumbers(studio);
        CheckOtherEdition(studio, samples);
    }

    // The rules are the program's (05-112, B2 and B3): a project has only the numbers
    static void CheckOwnerOfRules(Document studio)
    {
        var usual = ProjectSetup.Current;
        const string rules = """{"extron":{"numbers":{"objectId":["page","layer"],"controlId":["slider"]}}}""";
        // As 0.5.0 wrote it, with a rule that is short of one kind
        var data = studio.Snapshot();
        data["integrations"] = JsonNode.Parse(rules);
        string written = Envelope(data);

        // Without rules of its own a program gives none, keeps what is there, and copies still get a number of their own
        var here = Document.Read(written);
        var added = here.AddLayer("home", "button", new PixelRect(0, 0, 100, 50));
        var copied = here.DuplicateLayers(["open-audio"]).Document;
        Check(here.Serialize() == written && LayerOf(added.Document, added.Key)["integrations"] is null && Unique(copied) &&
            copied.Snapshot()["pages"]![0]!["layers"]!.AsArray().Count(layer => layer!.FindId("controlId") is not null) == 2,
            "numbers: a program without rules gives no new ones and keeps those of the project");

        ProjectSetup.Current = usual with { Numbers = [new("extron", "objectId", ["page", "layer"]), new("extron", "controlId", ["slider"])] };
        try
        {
            var before = Document.Read(written).AddLayer("home", "button", new PixelRect(0, 0, 100, 50));
            string old = before.Document.Serialize(), had = Holds(before.Document);
            Check(LayerOf(before.Document, before.Key).FindId("controlId") is null, "numbers: a kind without a rule has none");
            ProjectSetup.Current = usual with { Numbers = StudioNumbers };
            var now = Document.Read(old);
            Check(LayerOf(now, before.Key).FindId("controlId") == 1 && Holds(now) == had.Replace($"{before.Key}=1/-", $"{before.Key}=1/1") && had.Contains($"{before.Key}=1/-") && now.Snapshot()["integrations"] is null &&
                Document.Read(old).Serialize() == now.Serialize() && Document.Read(now.Serialize()).Serialize() == now.Serialize(),
                "numbers: a kind that got a rule later has its number in an old project, the others stay as they were");

            // Whatever is written of the rules there: this program goes by its own
            foreach (string odd in new[] { """{"objectId":"page"}""", """{"objectId":[7]}""", "[]", "7", "null" })
                Check(Document.Read(written.Replace("""{"objectId":["page","layer"],"controlId":["slider"]}""", odd)).Serialize() == studio.Serialize(), "numbers: rules in the project are not read: " + odd);
            var more = studio.Snapshot();
            more["integrations"] = JsonNode.Parse("""{"extron":{"numbers":{"objectId":["page"]},"room":"B-12"},"acme":{"numbers":{"join":["button"]}}}""");
            Check(Document.Read(Envelope(more)).Snapshot()["integrations"]!.ToJsonString() == """{"extron":{"room":"B-12"},"acme":{"numbers":{"join":["button"]}}}""",
                "numbers: all else a project says of this maker, and everything of another one, stays");
        }
        finally { ProjectSetup.Current = usual; }

        static JsonNode LayerOf(Document document, string key) => document.Snapshot()["pages"]![0]!["layers"]!.AsArray().Single(layer => (string)layer!["key"]! == key)!;
    }

    static void CheckStudioNumbers(Document studio, string samples)
    {
        Check(Document.Read(File.ReadAllText(Path.Combine(samples, "audio-studio-2.json"))).Serialize() == studio.Serialize(), "a project whose elements have their numbers opens as it is");
        var button = studio.AddLayer("home", "button", new PixelRect(0, 0, 100, 50));
        var label = button.Document.AddLayer("home", "label", new PixelRect(0, 60, 100, 50));
        var page = label.Document.AddPage("More");
        var layers = page.Document.Snapshot()["pages"]![0]!["layers"]!.AsArray();
        Check(layers[1]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"controlId":1,"objectId":1}}}""" && layers[2]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":2}}}""" &&
            page.Document.Snapshot()["pages"]![2]!["page"]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":3}}}""" && Unique(page.Document), "new elements of a Studio project get the next numbers, each kind its own");
        const string path = "integrations.extron.ids.controlId";
        var set = button.Document.WithProperty(button.Key, path, " 9000 ");
        Check(set.Snapshot()["pages"]![0]!["layers"]![1]!["integrations"]!["extron"]!["ids"]!["controlId"]!.GetValue<int>() == 9000, "a number is set by hand");
        foreach (var (value, why) in new[] { ("8101", "one that is taken"), ("0", "zero"), ("65536", "one too large"), ("1.5", "a fraction"), ("", "nothing") })
            Reject(() => button.Document.WithProperty(button.Key, path, value), "a number by hand: " + why);
        Reject(() => label.Document.WithProperty(label.Key, path, "9000"), "a number a label does not have");
        const string item = "integrations.extron.ids.objectId";
        Reject(() => button.Document.WithProperty(button.Key, item, "9000"), "an Object ID, whose rule leaves it to the program");
        Reject(() => button.Document.WithProperty("home", item, "9000", screen: true), "an Object ID of a page");
        Reject(() => button.Document.WithProperty(button.Key, "integrations", "9000"), "all of a maker's data as one number");
        var refused = new EditorSession(button.Document);
        try { refused.EditProperty(button.Key, item, "9000"); } catch (InvalidOperationException) { }
        Check(refused.Document.Serialize() == button.Document.Serialize() && !refused.Undo(), "an Object ID that is refused leaves no step to undo");
        foreach (var (op, key) in new[] { ("setProperty", "layer"), ("setScreenProperty", "screen") })
            Reject(() => EditorCommands.ApplyAll(studio, new JsonArray(new JsonObject { ["op"] = op, [key] = key == "layer" ? "open-audio" : "home", ["field"] = "integrations.extron.ids.objectId", ["value"] = "7" })), "an agent sets no numbers: " + op);

        foreach (string field in new[] { path, item })
            Reject(() => EditorCommands.ApplyAll(studio, new JsonArray(new JsonObject { ["op"] = "setProperty", ["layer"] = "open-audio", ["field"] = field, ["value"] = "7" })), "an agent sets no number of a control: " + field);

        // The Offline Page made and switched off again leaves nothing, although it got a number
        Check(studio.WithSpecialScreen(true).Snapshot()["offline"]!["page"]!["integrations"] is not null && studio.WithSpecialScreen(true).WithSpecialScreen(false).Serialize() == studio.Serialize(), "Offline Page: with a number, it still leaves nothing when it is off");

        // Two numbers of one kind are found whoever's they are, on the Offline Page as well
        var twice = studio.WithSpecialScreen(true).Snapshot();
        foreach (var (place, id) in new[] { (twice["pages"]![0]!["page"]!, 5), (twice["offline"]!["page"]!, 6) })
            place["integrations"]!["acme"] = JsonNode.Parse($$$"""{"ids":{"join":{{{id}}}}}""");
        bool apart = Unique(Document.Read(Envelope(twice)));
        twice["offline"]!["page"]!["integrations"]!["acme"]!["ids"]!["join"] = 5;
        Check(apart && !Unique(Document.Read(Envelope(twice))), "numbers used twice are found for any integration");

        // Every number up to the last one is given
        var full = new Integrations.Numbers(Enumerable.Range(1, 65534).Select(id => new JsonObject { ["integrations"] = new JsonObject { ["acme"] = new JsonObject { ["ids"] = new JsonObject { ["join"] = id } } } }));
        var rule = new NumberRule("acme", "join", ["button"]);
        var final = new JsonObject { ["kind"] = "button" };
        ProjectSetup.Current = ProjectSetup.Current with { Numbers = [rule] };
        full.Make(final);
        Check(final["integrations"]!["acme"]!["ids"]!["join"]!.GetValue<int>() == 65535, "the last free number is given");
        Reject(() => full.Make(new JsonObject { ["kind"] = "button" }), "a number when all are taken");

        // From a project without numbers, and back into one
        ProjectSetup.Current = ProjectSetup.Current with { Numbers = [] };
        var plain = Document.Create("wide", "Plain");
        var bare = plain.AddLayer("page-1", "button", new PixelRect(0, 0, 100, 50));
        ProjectSetup.Current = ProjectSetup.Current with { Numbers = StudioNumbers };
        var pasted = studio.PasteLayers(bare.Document.TakeLayers([bare.Key], ""), ["home"]);
        var given = pasted.Document.Snapshot()["pages"]![0]!["layers"]!.AsArray()[^1]!;
        Check(given["integrations"]!.ToJsonString() == """{"extron":{"ids":{"controlId":1,"objectId":1}}}""" && Unique(pasted.Document), "a control from a project without numbers gets them where they are needed");
        Check(plain.Snapshot()["integrations"] is null && bare.Document.Snapshot()["pages"]![0]!["layers"]![0]!["integrations"] is null, "without a setup a project has no numbers");
        var taken = JsonNode.Parse(File.ReadAllText(Path.Combine(samples, "audio-studio-2.json")))!["document"]!["pages"]![0]!["layers"]![0]!.DeepClone();
        string clip = new JsonObject { ["schema"] = "extron-studio/layers-1", ["origin"] = "", ["screen"] = "home", ["layers"] = new JsonArray(taken), ["links"] = new JsonArray() }.ToJsonString();
        var fromStudio = studio.PasteLayers(LayerClip.Read(studio.TakeLayers(["open-audio"], "").Write())!, ["home"]).Document;
        Check(Unique(fromStudio) && fromStudio.Snapshot()["pages"]![0]!["layers"]!.AsArray()[^1]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":102,"controlId":8102}}}""" &&
            new[] { "extron-studio/layers-1", "jilo/layers-1", "other/layers-2" }.All(schema => LayerClip.Read(clip.Replace("extron-studio/layers-1", schema)) is null), "layers copied in this version are pasted, those of an earlier one or of another program are not");
    }

    static void CheckOtherEdition(Document studio, string samples)
    {
        var bare = Document.Create("wide", "Plain").AddLayer("page-1", "button", new PixelRect(0, 0, 100, 50));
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
            // The agent makes this edition's files alone, and works on those of earlier versions
            string folder = Directory.CreateTempSubdirectory("agent-formats").FullName;
            try
            {
                using var agent = new AgentWorkspace(folder);
                agent.Create("room.sgdl", "wall", "Room");
                foreach (string other in new[] { "room.jilo", "room.studio.json", "room.json" })
                {
                    Reject(() => agent.Create(other, "wall", "Room"), "setup: an agent makes no " + other);
                    File.Copy(Path.Combine(samples, "audio-v2.json"), Path.Combine(folder, other));
                    string revision = agent.Overview(other)["revision"]!.ToString();
                    agent.Edit(other, revision, new JsonArray(new JsonObject { ["op"] = "setScreenProperty", ["screen"] = "home", ["field"] = "name", ["value"] = "Lobby" }), dryRun: false);
                    Check(agent.Overview(other)["screens"]![0]!["name"]!.ToString() == "Lobby", "setup: an agent opens and saves an earlier " + other);
                }
                Check(File.Exists(Path.Combine(folder, "room.sgdl")), "setup: an agent makes this edition's files");
            }
            finally { Directory.Delete(folder, true); }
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
            Check(both == """{"acme":{"ids":{"join":4,"place":7}}}""", "setup: in a project of another edition new elements get the numbers of this one");
            Check(PanelSections.All.Contains(PanelSections.Ids) && PanelSections.All.Contains(PanelSections.ObjectId) && !PanelSections.Usual.Contains(PanelSections.ObjectId) && ControlBar.Sections(EditorMode.Design).Contains("id") &&
                !ControlBar.Usual(EditorMode.Design).Contains("id") && ControlBar.Usual(EditorMode.Logic)[^1] == "ids", "setup: the panels have a place for the numbers");
            string text = one.Serialize();
            ProjectSetup.Current = usual;
            var elsewhere = Document.Read(text);
            Check(elsewhere.Serialize() == text && elsewhere.Preset == "wall" && elsewhere.Size == new CanvasSize(900, 600) && Unique(elsewhere.AddLayer("page-1", "button", new PixelRect(0, 0, 9, 9)).Document), "setup: every other edition opens the project as it is and goes on with it");
            Reject(() => elsewhere.WithCanvasSize(new(10, 10)), "a size over the preset of another edition");
        }
        finally { ProjectSetup.Current = usual; }

        Check(!PanelSections.All.Contains(PanelSections.Ids) && !ControlBar.Usual(EditorMode.Logic).Contains("ids"), "without numbers the panels have no place for them");
    }
}

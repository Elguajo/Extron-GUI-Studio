using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;

internal static partial class Program
{
    // 02-006: preset, start page, Offline Page, button states and resource references.
    static void CheckDocumentModel(Document home)
    {
        var empty = Document.Create("landscape", "Room");
        var data = empty.Snapshot();
        Check(empty.Size == new CanvasSize(1280, 800) && empty.Behavior!.StartPage == "page-1" &&
            data["pages"]!.AsArray().Count == 1 && data["pages"]![0]!["page"]!["name"]!.GetValue<string>() == "Page 1" &&
            !data["pages"]![0]!["page"]!.AsObject().ContainsKey("integrations") &&
            data["popups"]!.AsArray().Count == 0 && data["resources"]!.AsArray().Count == 0 &&
            data["links"]!.AsArray().Count == 0, "an empty project has one start page, no Offline Page and no device numbers, 1280 x 800");
        Check(string.Join(",", data.Select(field => field.Key)) == "profile,name,startPage,pages,popups,resources,links",
            "version 4 fields in canonical order");

        string before = empty.Serialize();
        var audio = empty.AddPage("Audio");
        var edited = audio.Document.WithStartPage(audio.Key).WithSpecialScreen(true);
        var reopened = Document.Read(edited.Serialize());
        var pages = reopened.Snapshot()["pages"]!.AsArray();
        Check(audio.Key == "page-2" && pages.Count == 2 && pages[1]!["page"]!.FindId("objectId") is null &&
            reopened.Behavior!.StartPage == "page-2" && reopened.Behavior.StartPreview().Page == "page-2" &&
            reopened.Snapshot()["offline"]!["enabled"]!.GetValue<bool>() &&
            JsonNode.DeepEquals(reopened.Snapshot(), edited.Snapshot()) && empty.Serialize() == before,
            "start page and Offline Page survive save and reopen");
        Check(Document.Create("portrait", "Lectern").Size == new CanvasSize(320, 480),
            "300M Portrait is 320 x 480");

        var linked = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        string linkedBefore = linked.Serialize();
        Reject(() => edited.WithStartPage("missing"), "unknown start page");
        Reject(() => linked.WithStartPage("volume"), "popup cannot be the start page");
        Reject(() => edited.WithStartPage("offline"), "Offline Page cannot be the start page");
        Reject(() => edited.AddPage("Page 1"), "page name already taken");
        Reject(() => edited.AddPage("offline page"), "Offline Page name is reserved");
        Reject(() => edited.AddPage(" "), "page needs a name");
        Reject(() => Document.Create("tlp-pro-999", "Room"), "unknown preset on create");
        Check(edited.Serialize() == reopened.Serialize() && linked.Serialize() == linkedBefore,
            "rejected page edits leave documents unchanged");

        // Home in version 2: Mute keeps three states, an image resource and a reserved style reference.
        var upgraded = home.WithLinks([]).Snapshot();
        upgraded["resources"]!.AsArray().Add(new JsonObject
        {
            ["key"] = "mute-icon", ["file"] = "assets/mute-icon.png", ["resourceName"] = "Mute Icon.png"
        });
        var states = upgraded["pages"]![0]!["layers"]![2]!["states"]!;
        states["normal"]!["image"] = "mute-icon";
        states["feedback"]!["image"] = "mute-icon";
        states["feedback"]!["style"] = "alert";
        string text = Envelope(upgraded);
        var homeAgain = Document.Read(Document.Read(text).Serialize());
        var mute = homeAgain.Snapshot()["pages"]![0]!["layers"]![2]!;
        Check(homeAgain.Size == new CanvasSize(1280, 800) &&
            JsonNode.DeepEquals(mute["states"], states) && mute["states"]!.AsObject().Count == 3 &&
            JsonNode.DeepEquals(homeAgain.Snapshot()["resources"], upgraded["resources"]) &&
            homeAgain.Snapshot()["pages"]![0]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>())
                .SequenceEqual(["card", "title", "mute", "volume"]),
            "Home in version 2 keeps layer order, three Mute states, image and style references");

        RejectEdit(upgraded, d => d["profile"] = "tlp-pro-999", "unknown preset on read");
        Reject(() => Document.Read(Envelope(upgraded, "jilo/2")), "version 2 without Offline Page");
        static JsonObject Offline(JsonNode enabled, string name = "Offline Page") => new()
        {
            ["enabled"] = enabled, ["page"] = new JsonObject { ["key"] = "offline", ["name"] = name }, ["layers"] = new JsonArray()
        };
        RejectEdit(upgraded, d => d["offline"] = Offline("yes"), "Offline flag must be true or false");
        RejectEdit(upgraded, d => d["offline"] = Offline(true, "Away"), "the Offline Page has its name");
        RejectEdit(upgraded, d => d["offline"] = null, "an Offline Page is there or is not");
        RejectEdit(upgraded, d => d["integrations"] = new JsonObject { ["extron"] = 5 }, "an integration keeps an object");
        RejectEdit(upgraded, d => Mute(d)["integrations"] = new JsonArray(), "a layer's integrations are an object");
        RejectEdit(upgraded, d => Mute(d)["states"]!["normal"]!["image"] = "missing", "state image needs a known resource");
        RejectEdit(upgraded, d => d["resources"]!.AsArray().Add(new JsonObject
        {
            ["key"] = "mute-icon", ["file"] = "assets/other.png", ["resourceName"] = "Other.png"
        }), "duplicate resource key");
        RejectEdit(upgraded, d => d["resources"]![0]!["file"] = "../mute.png", "resource file must be assets/<name>.png");
        RejectEdit(upgraded, d => d["resources"]![0]!["resourceName"] = "mute.bmp", "resource name must be a PNG name");
        RejectEdit(upgraded, d => Mute(d)["states"]!.AsObject().Remove("pressed"), "button needs all three states");
        RejectEdit(upgraded, d => Mute(d)["states"]!["pressed"]!["name"] = "Normal", "state names are unique");
        RejectEdit(upgraded, d => Mute(d)["states"]!["normal"]!["style"] = 7, "style reference is a key");
        RejectEdit(upgraded, d => d["pages"]![0]!["page"]!["name"] = "Offline Page", "screen names are unique");
    }

    // A program that makes no special screen says nothing of one, and keeps the one a project came with (05-112, C4)
    static void CheckNoSpecialScreen()
    {
        var usual = ProjectSetup.Current;
        ProjectSetup.Current = usual with { Special = null };
        try
        {
            var plain = Document.Create("landscape", "Plain");
            Check(plain.SpecialName is null && !EditorCommands.Operations.Any(op => op.Name.Contains("Offline") || op.Summary.Contains("Offline")) && !EditorCommands.Overview(plain).ToJsonString().Contains("offline", StringComparison.OrdinalIgnoreCase),
                "no special screen: neither a project nor the agent knows of one");
            Reject(() => plain.WithSpecialScreen(true), "a special screen in a program that makes none");
            Reject(() => EditorCommands.ApplyAll(plain, new JsonArray(new JsonObject { ["op"] = "setOfflinePage", ["enabled"] = true })), "an agent has no operation for it");
            Check(plain.AddPage("Offline Page").Document.WithSpecialScreen(false).Behavior!.Issues.Count == 0, "no special screen: its name is as free as any");

            // One that came with a project of an earlier version
            var old = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")))!;
            old["document"]!["offline"]!["enabled"] = true;
            var kept = Document.Read(old.ToJsonString());
            var session = new EditorSession(kept);
            Check(kept.SpecialName == "Offline Page" && session.Screens[^1] is { Kind: ScreenKind.Special, Name: "Offline Page" } && Document.Read(kept.Serialize()).Serialize() == kept.Serialize() &&
                EditorCommands.Overview(kept)["specialScreen"]!.GetValue<bool>(), "no special screen: the one of an old project is shown and saved");
            Reject(() => kept.AddPage("Offline Page"), "a second screen with its name");
            Reject(() => kept.WithProperty("offline", "name", "Away", screen: true), "another name for it");
            session.ToggleSpecialScreen();
            Check(session.Screens.All(screen => screen.Kind != ScreenKind.Special) && session.Document.Snapshot()["offline"]!["page"]!.FindId("objectId") == 65535, "no special screen: switched off, it stays in the project with its number");
            session.ToggleSpecialScreen();
            Check(session.Document.Serialize() == kept.Serialize() && session.Undo() && session.Undo() && session.Document.Serialize() == kept.Serialize(), "no special screen: and is switched on again");
        }
        finally { ProjectSetup.Current = usual; }
    }

    // docs/schema-4.ru.md: the Offline Page is there once it is asked for, a device maker's data goes along unread
    static void CheckIntegrations(Document audio, string root)
    {
        var plain = Document.Create("landscape", "Room");
        var on = plain.WithSpecialScreen(true);
        var filled = on.AddLayer("offline", "label", new PixelRect(10, 10, 200, 40)).Document;
        var off = Document.Read(filled.WithSpecialScreen(false).Serialize());
        Check(plain.WithSpecialScreen(false).Serialize() == plain.Serialize() && on.WithSpecialScreen(false).Serialize() == plain.Serialize(), "Offline Page: empty and off, it leaves nothing in the project");
        Check(off.Snapshot()["offline"]!["layers"]!.AsArray().Count == 1 && off.WithSpecialScreen(true).Serialize() == filled.Serialize(), "Offline Page: switched off with a layer on it, it comes back whole");
        var session = new EditorSession(plain);
        string before = session.Document.Serialize();
        session.ToggleSpecialScreen();
        Check(session.Screens[^1] is { Kind: ScreenKind.Special, Key: "offline" } && session.Undo() && session.Document.Serialize() == before && session.Redo() && session.Screens.Count == 2, "Offline Page: on and off by undo");
        Reject(() => plain.WithProperty("page-1", "name", "offline page", screen: true), "Offline Page name is reserved while there is none");

        // Off and empty, but not as it was made: what it holds stays for later
        var usual = ProjectSetup.Current;
        ProjectSetup.Current = usual with { Numbers = [new("acme", "place", ["page"])] };
        try
        {
            foreach (var (integrations, why) in new[]
            {
                ("""{"acme":{"ids":{"place":4321}}}""", "a number of its own"),
                ("""{"acme":{"ids":{"place":1}},"other":{"note":"keep"}}""", "data of an integration the editor does not know"),
                ("""{"acme":{"ids":{"place":2},"note":"keep"}}""", "more than the number")
            })
            {
                var numbered = plain.Snapshot();
                numbered["pages"]![0]!["page"]!["integrations"] = JsonNode.Parse("""{"acme":{"ids":{"place":1000}}}""");
                var made = Document.Read(Envelope(numbered)).WithSpecialScreen(true);
                Check(made.Snapshot()["offline"]!["page"]!["integrations"]!.ToJsonString() == """{"acme":{"ids":{"place":1}}}""" && made.WithSpecialScreen(false).Snapshot()["offline"] is null, "Offline Page: with the number it was given, it leaves nothing");
                var own1 = made.Snapshot();
                own1["offline"]!["page"]!["integrations"] = JsonNode.Parse(integrations);
                var holds = Document.Read(Envelope(own1));
                var kept1 = Document.Read(holds.WithSpecialScreen(false).Serialize());
                Check(kept1.Snapshot()["offline"] is { } page && !page["enabled"]!.GetValue<bool>() && page["page"]!["integrations"]!.ToJsonString() == integrations &&
                    kept1.WithSpecialScreen(true).Serialize() == holds.Serialize(), "Offline Page: switched off, it keeps " + why);
            }
        }
        finally { ProjectSetup.Current = usual; }

        // Data of two makers, one of them unknown, on the project, a page and a layer
        var data = audio.Snapshot();
        data["integrations"] = new JsonObject { ["acme"] = new JsonObject { ["room"] = "B-12", ["list"] = new JsonArray(1, 2.5, null) } };
        data["pages"]![0]!["page"]!["integrations"]!["acme"] = new JsonObject { ["ids"] = new JsonObject { ["join"] = 7 } };
        var layer = data["pages"]![0]!["layers"]![0]!;
        layer["integrations"]!["acme"] = new JsonObject { ["ids"] = new JsonObject { ["join"] = 8, ["word"] = "x" }, ["note"] = "keep" };
        var kept = Document.Read(Envelope(data));
        string own = data["integrations"]!.ToJsonString(), noted = layer["integrations"]!.ToJsonString();
        Check(JsonNode.DeepEquals(kept.Snapshot(), data), "integrations: read and handed on as they are");
        var copied = kept.DuplicateLayer("open-audio");
        var layers = copied.Document.Snapshot()["pages"]![0]!["layers"]!.AsArray();
        Check(layers[0]!["integrations"]!.ToJsonString() == noted &&
            layers[1]!["integrations"]!.ToJsonString() == """{"extron":{"ids":{"objectId":102,"controlId":8102}},"acme":{"ids":{"join":9,"word":"x"},"note":"keep"}}""", "integrations: a copy gets the next free number of every kind, the rest is copied");
        session = new EditorSession(kept);
        session.Select("open-audio");
        session.Nudge(5, 0);
        string cut = "";
        session.CutSelection(clip => cut = clip.Write());
        session.PasteInPlace(LayerClip.Read(cut)!);
        Check(session.Layer("open-audio")!.Data["integrations"]!.ToJsonString() == noted && session.Document.Snapshot()["integrations"]!.ToJsonString() == own, "integrations: cut and pasted layers keep theirs, edits do not touch them");

        // The first save over a file of an earlier version leaves a copy of it, the next ones do not
        string dir = Directory.CreateDirectory(Path.Combine(root, "earlier")).FullName, copies = Path.Combine(dir, "Before jilo-4"), path = Path.Combine(dir, "Room.studio.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json"), path);
        byte[] old = File.ReadAllBytes(path);
        ProjectFile.EarlierFolder = copies;
        try
        {
            using var file = ProjectFile.Open(path);
            file.Save(file.Saved);
            Check(!Directory.Exists(copies) && File.ReadAllBytes(path).SequenceEqual(old), "an earlier version: opened and saved without a change, the file stays as it is");
            file.Save(file.Saved.WithName("One"));
            file.Save(file.Saved.WithName("Two"));
            Check(Directory.GetFiles(copies) is [var copy] && Path.GetFileName(copy).StartsWith("Room ") && copy.EndsWith(".studio.json") && File.ReadAllBytes(copy).SequenceEqual(old) &&
                File.ReadAllText(path).Contains("\"jilo/4\""), "an earlier version: a copy of it is kept before the first save in version 4");
        }
        finally { ProjectFile.EarlierFolder = null; }

        // Projects of one name, saved within a second: each has its copy. Two seconds may begin on the way, so several of them.
        byte[] Earlier(string folder, string name)
        {
            string file = Path.Combine(Directory.CreateDirectory(Path.Combine(dir, folder)).FullName, "Hall.json");
            byte[] bytes = [.. old, .. System.Text.Encoding.UTF8.GetBytes(new string(' ', name.Length))];
            File.WriteAllBytes(file, bytes);
            using var project = ProjectFile.Open(file);
            project.Save(project.Saved.WithName(name));
            return bytes;
        }
        string many = Path.Combine(dir, "Many"), blocked = Path.Combine(dir, "Blocked");
        try
        {
            ProjectFile.EarlierFolder = many;
            var each = Enumerable.Range(1, 6).Select(n => Earlier("hall" + n, new string('x', n))).ToList();
            var held = Directory.GetFiles(many).Select(File.ReadAllBytes).ToList();
            Check(held.Count == 6 && each.All(bytes => held.Any(bytes.SequenceEqual)), $"an earlier version: projects of one name have a copy each ({held.Count} of 6)");

            // A file stands where the folder should be, so the copy goes beside the project
            File.WriteAllText(blocked, "");
            ProjectFile.EarlierFolder = blocked;
            byte[] beside = Earlier("beside", "Beside");
            var files = Directory.GetFiles(Path.Combine(dir, "beside"));
            Check(files.Length == 2 && files.Single(file => Path.GetFileName(file) != "Hall.json") is var spare && Path.GetFileName(spare).StartsWith("Hall ") && File.ReadAllBytes(spare).SequenceEqual(beside),
                "an earlier version: without its folder the copy is kept beside the project");
        }
        finally { ProjectFile.EarlierFolder = null; }
    }

    static JsonNode Mute(JsonObject data) => data["pages"]![0]!["layers"]![2]!;

    static void RejectEdit(JsonObject data, Action<JsonObject> edit, string message)
    {
        var copy = data.DeepClone().AsObject();
        edit(copy);
        Reject(() => Document.Read(Envelope(copy)), message);
    }
}

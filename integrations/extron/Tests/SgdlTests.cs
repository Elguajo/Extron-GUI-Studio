using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Editor.Core.Model;
using Extron.Studio.Sgdl;

// 06-008: the .sgdl container and the example of its specification, section 8, without a window.
internal static partial class Program
{
    static void CheckSgdl(string root)
    {
        string dir = Directory.CreateDirectory(Path.Combine(root, "sgdl")).FullName;
        string samples = Path.Combine(AppContext.BaseDirectory, "Sgdl");
        // The example is taken from the specification itself, so the two cannot drift apart
        string text = Regex.Match(File.ReadAllText(Path.Combine(samples, "SGDL_SPEC.ru.md")).ReplaceLineEndings("\n"),
            "```json\n(\\{\n  \"format\": \"sgdl/0\\.1\".*?)```", RegexOptions.Singleline).Groups[1].Value;
        var example = JsonNode.Parse(text)!.AsObject();
        string file = Path.Combine(dir, "TwoPages.sgdl"), copy = Path.Combine(dir, "TwoPages copy.sgdl");
        File.Copy(Path.Combine(samples, "two-pages.sgdl"), file);  // packed by another program (Python's zipfile)
        byte[] original = File.ReadAllBytes(file);

        var project = SgdlProject.Read(original);
        Check(JsonNode.DeepEquals(project.Snapshot(), example) && project is { Name: "Two pages", Size: { Width: 1280, Height: 800 }, Profile: "tlp-pro-1025m" } &&
            string.Join(' ', project.Controls) == "open-audio audio-home", "sgdl: the example of the specification opens from a ZIP of another program");
        File.WriteAllBytes(copy, project.Write());
        var again = SgdlProject.Read(File.ReadAllBytes(copy));
        Check(again.Snapshot().ToJsonString() == example.ToJsonString() && again.Write().SequenceEqual(project.Write()) && File.ReadAllBytes(file).SequenceEqual(original),
            "sgdl: a copy holds every value in its order, the same project gives the same bytes, the original is untouched");
        using (var zip = ZipFile.OpenRead(copy)) Check(zip.Entries.Select(entry => entry.FullName).SequenceEqual(["project.json"]), "sgdl: one project.json in the container");

        // What is inherited and from where
        static string Look(SgdlProject of, string control) => string.Join(' ', new[] { "normal", "pressed", "feedback" }.Select(state =>
            $"{of.Control(control)["states"]![state]!["text"]}/{of.Control(control)["states"]![state]!["fill"]}"));
        Check(Look(project, "open-audio") == "Audio/#284266 Audio/#396293 Audio/#19704D" && Look(project, "audio-home") == "Home/#284266 Home/#396293 Home/#19704D",
            "sgdl: a placement shows its own caption in every state, the other one the component's");
        var shown = project.Control("open-audio");
        Check(shown["id"]!.ToString() == "open-audio" && shown["rect"]!.ToJsonString() == "[40,40,200,72]" && shown["font"]!["size"]!.GetValue<int>() == 24 && !shown.ContainsKey("instance") &&
            shown["states"]!["normal"]!["textColor"]!.ToString() == "#FFFFFF" && !shown["states"]!["normal"]!.AsObject().ContainsKey("style") && shown["states"]!["pressed"]!["textAlign"]!.ToString() == "middle-center",
            "sgdl: a shown control is complete, with its own id and rect");
        var renamed = new[] { "normal", "pressed", "feedback" }.Aggregate(project, (p, state) => p.WithTemplate("nav-button", $"/states/{state}/text", "Главная"));
        Check(Look(renamed, "open-audio") == Look(project, "open-audio") && Look(renamed, "audio-home") == "Главная/#284266 Главная/#396293 Главная/#19704D",
            "sgdl: a new caption of the component reaches only the placement without its own");
        var styled = project.WithStyle("primary", "fill", "#112233");
        Check(Look(styled, "open-audio") == "Audio/#112233 Audio/#396293 Audio/#19704D" && Look(styled, "audio-home") == "Home/#112233 Home/#396293 Home/#19704D",
            "sgdl: the style changes both normal fills and no pressed one");
        var reset = styled.WithValue("open-audio", "caption", null);
        Check(Look(reset, "open-audio") == Look(reset, "audio-home") && Look(styled, "open-audio").StartsWith("Audio") && Look(project.WithValue("audio-home", "caption", ""), "audio-home") == "/#284266 /#396293 /#19704D",
            "sgdl: a reset caption comes from the component again, an empty one stays empty, the project before is as it was");
        // The same words as the component's are still the placement's own
        var same = SgdlProject.Read(project.WithValue("audio-home", "caption", "Home").Write()).WithTemplate("nav-button", "/states/normal/text", "Start");
        Check(same.Control("audio-home")["states"]!["normal"]!["text"]!.ToString() == "Home", "sgdl: a value equal to the component's stays the placement's own after saving");
        File.WriteAllBytes(copy, SgdlProject.Read(reset.Write()).Write());
        var expected = example.DeepClone().AsObject();
        expected["styles"]![0]!["values"]!["fill"] = "#112233";
        expected["screens"]![0]!["controls"]![0]!["instance"]!["values"]!.AsObject().Remove("caption");
        Check(JsonNode.DeepEquals(SgdlProject.Read(File.ReadAllBytes(copy)).Snapshot(), expected), "sgdl: after the edits, saving and reopening only those two places differ: IDs, rects, order and links are kept");

        // Try goes Home → Audio → Home, also without the maker's numbers and without a panel
        static string Walk(SgdlProject of)
        {
            var run = of.Behavior.StartPreview();
            string pages = run.Page;
            foreach (string button in new[] { "open-audio", "open-audio", "audio-home" }) pages += run.Dispatch(button, ControlEvent.Press) ? " " + run.Page : " -";
            return pages;
        }
        var portable = SgdlProject.From(Changed(p => p["targets"] = new JsonObject()));
        var free = SgdlProject.From(Changed(p => { p["canvas"]!["width"] = 1366; p["targets"]!["extron-touchlink"]!.AsObject().Remove("profile"); }));
        Check(Walk(project) == "home audio - home" && Walk(portable) == Walk(project) && Look(portable, "open-audio") == Look(project, "open-audio") && portable.Profile is null, "sgdl: the links run the same without the maker's table");
        Check(free.Profile is null && SgdlProject.Read(free.Write()).Snapshot()["targets"]!["extron-touchlink"]!["objects"]!["open-audio"]!["controlId"]!.GetValue<int>() == 8110,
            "sgdl: a free canvas keeps its numbers without a panel");
        var extended = SgdlProject.From(Changed(p => { p["extensions"] = JsonNode.Parse("""{"org.example.review":{"notes":[1,[2,null],"Да"]}}"""); p["screens"]![0]!["later"] = 7; }));
        Check(SgdlProject.Read(extended.WithStyle("primary", "fill", "#445566").Write()).Snapshot() is var kept && kept["extensions"]!.ToJsonString() == extended.Snapshot()["extensions"]!.ToJsonString() && kept["screens"]![0]!["later"]!.GetValue<int>() == 7,
            "sgdl: fields this Studio does not know survive an edit and a save");
        var grouped = Changed(p => (Placed(p)["group"], Placed(p)["groupName"]) = ("group-1", "Зал"));
        Check(JsonNode.DeepEquals(SgdlProject.Read(SgdlProject.From(grouped).Write()).Snapshot(), grouped), "sgdl: a group and its name survive a save");
        Check(SgdlProject.From(Changed(p => p["screens"]![0]!["controls"]!.AsArray().Add(JsonNode.Parse("""{"id":"level","name":"Level","rect":[0,0,9,9],"type":"slider","min":0,"max":100,"fill":"#FFFFFF80"}"""))))
            .Control("level") is var level && level["trackColor"]!.ToString() == "#808080" && level["thumbWidth"]!.GetValue<int>() == 16 && level["fill"]!.ToString() == "#FFFFFF80", "sgdl: a control of its own takes the defaults of its type");

        // Every refusal names its kind, and nothing is half read
        JsonObject Changed(Action<JsonObject> change) { var p = example.DeepClone().AsObject(); change(p); return p; }
        void Refused(SgdlError kind, Action action, string what)
        {
            SgdlException? refusal = null;
            try { action(); }
            catch (SgdlException ex) { refusal = ex; }
            Check(refusal?.Error == kind, $"sgdl: {what} is refused as {kind} ({refusal?.Message})");
        }
        void Wrong(SgdlError kind, string what, Action<JsonObject> change) => Refused(kind, () => SgdlProject.Read(SgdlPackage.Write(Changed(change))), what);
        static JsonObject Placed(JsonObject p, int screen = 0) => p["screens"]![screen]!["controls"]![0]!.AsObject();
        static JsonObject Nav(JsonObject p) => p["components"]![0]!.AsObject();

        Wrong(SgdlError.Version, "a later structure", p => p["format"] = "sgdl/0.2");
        Wrong(SgdlError.Version, "a feature it must have", p => p["requires"]!.AsArray().Add("room-signals/1"));
        Wrong(SgdlError.Version, "a signal without that feature", p => p["signals"] = new JsonArray());
        Wrong(SgdlError.Version, "an unknown type of control", p => Nav(p)["template"]!["type"] = "gauge");
        Wrong(SgdlError.Identity, "one id for two controls", p => Placed(p, 1)["id"] = "open-audio");
        Wrong(SgdlError.Identity, "one id for a control and a screen", p => Placed(p)["id"] = "audio");
        Wrong(SgdlError.Reference, "a missing component", p => Placed(p)["instance"]!["component"] = "gone");
        Wrong(SgdlError.Reference, "a missing style", p => Nav(p)["template"]!["states"]!["normal"]!["style"] = "gone");
        Wrong(SgdlError.Reference, "a link to a missing page", p => p["links"]![0]!["target"] = "gone");
        Wrong(SgdlError.Reference, "a link to the offline page", p => p["links"]![0]!["target"] = "offline");
        Wrong(SgdlError.Reference, "a missing start page", p => p["start"] = "offline");
        Wrong(SgdlError.Reference, "a number for a missing control", p => p["targets"]!["extron-touchlink"]!["objects"]!["gone"] = JsonNode.Parse("""{"objectId":5}"""));
        Wrong(SgdlError.Reference, "a missing picture", p => Nav(p)["template"]!["states"]!["normal"]!["image"] = "gone");
        Wrong(SgdlError.Resource, "a picture, until they are read,", p => p["assets"]!.AsArray().Add(JsonNode.Parse("""{"id":"home-icon","name":"Home.png","file":"assets/home.png"}""")));
        Wrong(SgdlError.Parameter, "a value without a parameter", p => Placed(p)["instance"]!["values"]!["colour"] = "x");
        Wrong(SgdlError.Parameter, "a caption that is a number", p => Placed(p)["instance"]!["values"]!["caption"] = 5);
        Wrong(SgdlError.Parameter, "a parameter that changes the id", p => Nav(p)["parameters"]!["caption"]!["paths"]![0] = "/id");
        Wrong(SgdlError.Parameter, "two parameters of one field", p => Nav(p)["parameters"]!["again"] = Nav(p)["parameters"]!["caption"]!.DeepClone());
        Wrong(SgdlError.Target, "a wrong Object ID", p => p["targets"]!["extron-touchlink"]!["objects"]!["home"]!["objectId"] = "118");
        Wrong(SgdlError.Package, "a control both alone and of a component", p => Placed(p)["type"] = "label");
        Wrong(SgdlError.Package, "a rect without a width", p => Placed(p)["rect"]![2] = 0);
        Wrong(SgdlError.Package, "a wrong color", p => p["styles"]![0]!["values"]!["fill"] = "blue");
        Wrong(SgdlError.Package, "an id inside a component", p => Nav(p)["template"]!["id"] = "x");
        Wrong(SgdlError.Target, "an empty table of numbers", p => p["targets"]!["extron-touchlink"] = null);
        Wrong(SgdlError.Package, "a font of no size", p => Nav(p)["template"]!["font"]!["size"] = 0);
        Wrong(SgdlError.Package, "a font that is a string", p => Nav(p)["template"]!["font"] = "Arial");
        Wrong(SgdlError.Package, "a negative radius", p => Nav(p)["template"]!["radius"] = -1);
        Wrong(SgdlError.Package, "a lock that is a word", p => Placed(p)["locked"] = "yes");
        foreach (var (field, value) in new (string, JsonNode)[] { ("orientation", "up"), ("trackWidth", 0), ("trackRadius", -1), ("thumbHeight", "16"), ("thumbType", "star") })
            Wrong(SgdlError.Package, $"a slider with {field} {value.ToJsonString()}", p => p["screens"]![0]!["controls"]!.AsArray().Add(
                new JsonObject { ["id"] = "level", ["name"] = "Level", ["rect"] = new JsonArray(0, 0, 9, 9), ["type"] = "slider", ["min"] = 0, ["max"] = 100, ["fill"] = "#FFFFFF", [field] = value.DeepClone() }));
        Check(SgdlProject.From(Changed(p => Nav(p)["template"]!["font"] = new JsonObject { ["size"] = 30.5 })).Control("open-audio")["font"]!.ToJsonString() == """{"size":30.5,"family":"Arial","bold":false}""",
            "sgdl: a font takes only what it lacks from the defaults");
        Wrong(SgdlError.Package, "a canvas of no size", p => p["canvas"]!["width"] = 0);
        Refused(SgdlError.Parameter, () => project.WithTemplate("nav-button", "/type", "label"), "a change of the component's type");
        Refused(SgdlError.Package, () => project.WithStyle("primary", "fill", "red"), "a wrong color of the style");
        Reject(() => project.WithValue("gone", "caption", "x"), "sgdl: a value of a missing control");

        // The container itself
        byte[] Zip(params (string Name, byte[] Content)[] entries)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
                foreach (var (name, content) in entries) { using var to = zip.CreateEntry(name).Open(); to.Write(content); }
            return stream.ToArray();
        }
        byte[] good = Encoding.UTF8.GetBytes(text);
        void Bad(string what, byte[] bytes, SgdlError kind = SgdlError.Package) => Refused(kind, () => SgdlProject.Read(bytes), what);
        Bad("JSON under the name .sgdl", good);
        Bad("an empty file", []);
        Bad("a ZIP without a project", Zip());
        Bad("two projects", Zip(("project.json", good), ("project.json", good)));
        Bad("a path out of the container", Zip(("project.json", good), ("../project.json", good)));
        Bad("a file of another kind", Zip(("project.json", good), ("assets/run.exe", good)));
        Bad("a folder", Zip(("project.json", good), ("assets/", [])));
        Bad("a packed picture, until they are read,", Zip(("project.json", good), ("assets/home.png", good)), SgdlError.Resource);
        Bad("a byte order mark", Zip(("project.json", [0xEF, 0xBB, 0xBF, .. good])));
        Bad("text that is not UTF-8", Zip(("project.json", [.. "{\"name\":\""u8, 0xFF, .. "\"}"u8])));
        Bad("a key given twice", Zip(("project.json", Encoding.UTF8.GetBytes(text.Replace("\"requires\": [],", "\"requires\": [], \"requires\": [],")))));
        Bad("a list in place of the project", Zip(("project.json", "[]"u8.ToArray())));
        Bad("JSON nested too deep", Zip(("project.json", Encoding.UTF8.GetBytes("{\"x\":" + new string('[', 70) + new string(']', 70) + "}"))));
        Bad("a project larger than the limit", Zip(("project.json", new byte[SgdlPackage.LargestProject + 1])));
        Bad("a cut file", original[..(original.Length / 2)]);
        // Stored without compression one changed letter is still correct JSON: only the checksum tells
        using (var stored = new MemoryStream())
        {
            using (var zip = new ZipArchive(stored, ZipArchiveMode.Create, true)) { using var to = zip.CreateEntry("project.json", CompressionLevel.NoCompression).Open(); to.Write(good); }
            byte[] bytes = stored.ToArray();
            Check(JsonNode.DeepEquals(SgdlProject.Read(bytes).Snapshot(), example), "sgdl: a container without compression opens");
            bytes[bytes.AsSpan().IndexOf("Two pages"u8)] = (byte)'t';
            Bad("one damaged letter", bytes);
        }

        CheckSgdlFile(Directory.CreateDirectory(Path.Combine(dir, "file")).FullName, original, example);

        // The editor reads jilo/5 from a package (05-116). This draft structure is another one: refused by its name and left alone
        Reject(() => ProjectFile.Open(file), "sgdl: the editor does not take the draft structure for its own");
        Check(File.ReadAllBytes(file).SequenceEqual(original) && ProjectFile.Create(Path.Combine(dir, "Now.sgdl"), Document.Create("tlp-pro-1025m", "Now")).Use(f => !SgdlPackage.Is(File.ReadAllBytes(f.Path))),
            "sgdl: the refused file is untouched, a new project is still written as JSON");
    }

    // Open, save and copy on disk: section 10 of the specification
    static void CheckSgdlFile(string dir, byte[] original, JsonObject example)
    {
        string path = Path.Combine(dir, "TwoPages.sgdl"), copyPath = Path.Combine(dir, "TwoPages (copy).sgdl");
        string[] Files() => [.. Directory.GetFiles(dir).Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)];
        File.WriteAllBytes(path, original);

        var file = SgdlFile.Open(path);
        file.Save(SgdlProject.From(example));
        Check(!file.IsModified(file.Saved) && File.ReadAllBytes(path).SequenceEqual(original) && Files() is ["TwoPages.sgdl"],
            "sgdl file: opening and saving without a change write nothing");
        var edited = file.Saved.WithStyle("primary", "fill", "#112233").WithValue("open-audio", "caption", null);
        var copy = SgdlFile.Create(copyPath, edited);
        Check(file.IsModified(edited) && !copy.IsModified(edited) && File.ReadAllBytes(path).SequenceEqual(original) && SgdlFile.Open(copyPath) is var opened &&
            opened.Saved.SameAs(edited) && opened.Revision == copy.Revision, "sgdl file: a copy holds the edits, the original is untouched");
        Reject(() => SgdlFile.Create(copyPath, file.Saved), "sgdl file: a copy does not overwrite a file");
        string before = file.Revision;
        file.Save(edited);
        Check(!file.IsModified(edited) && file.Revision != before && SgdlFile.Open(path).Saved.SameAs(edited) && Files().Length == 2, "sgdl file: a save replaces the file and leaves no temporary one");

        // Another window saved first
        var other = SgdlFile.Open(path);
        other.Save(edited.WithStyle("primary", "fill", "#445566"));
        var mine = edited.WithValue("audio-home", "caption", "Back");
        SgdlConflictException? conflict = null;
        try { file.Save(mine); }
        catch (SgdlConflictException ex) { conflict = ex; }
        Check(conflict?.Revision == other.Revision && file.IsModified(mine) && SgdlFile.Open(path).Saved.SameAs(other.Saved), "sgdl file: a later save does not cover the other window's");
        File.WriteAllBytes(path, original[..100]);
        conflict = null;
        try { file.Save(mine); }
        catch (SgdlConflictException ex) { conflict = ex; }
        Check(conflict is not null && File.ReadAllBytes(path).SequenceEqual(original[..100]), "sgdl file: a file damaged from outside is a conflict too");
        File.Delete(path);
        Reject(() => file.Save(mine), "sgdl file: a file that is gone is not made again");
        Check(Files() is ["TwoPages (copy).sgdl"], "sgdl file: refused saves leave nothing behind");

        // Only Windows refuses to replace a file another program holds open
        if (OperatingSystem.IsWindows())
        {
            byte[] kept = File.ReadAllBytes(copyPath);
            using (new FileStream(copyPath, FileMode.Open, FileAccess.Read, FileShare.Read)) Reject(() => copy.Save(mine), "sgdl file: a busy file is not written");
            Check(copy.IsModified(mine) && File.ReadAllBytes(copyPath).SequenceEqual(kept) && Files().Length == 1, "sgdl file: after a failed write the old file stays, the project is still modified");
            copy.Save(mine);
            Check(SgdlFile.Open(copyPath).Saved.SameAs(mine), "sgdl file: the next save succeeds");
        }
        using (var large = File.Create(path)) large.SetLength(SgdlFile.LargestFile + 1);
        SgdlException? refused = null;
        try { SgdlFile.Open(path); }
        catch (SgdlException ex) { refused = ex; }
        Check(refused?.Error == SgdlError.Package, $"sgdl file: a file over the limit is refused before it is read ({refused?.Message})");
        File.Delete(path);
    }
}

using System.IO;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Editor.Core.Model;
using Extron.Studio.Export;
using Editor.Windows;
using Extron.Studio;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Generation;
using ExtronStudio.Gdl.Nrbf;

internal static partial class Program
{
    // ProjectGCP of the prototype GUI Designer opened, verified 0/0, saved and reopened (E-012, E-014).
    const string PrototypePayloadSha = "5A5F756CF5F18310F4B378D7A7DDA3DE15217B331D310F5E7CA93A633DB7F984";
    static readonly Guid FixedId = new("0b4c4a8e-1f2d-4c3b-9a5e-6d7f8091a2b3");

    // 04-015: Document → ProjectSpec → HomeGenerator.CreateFile without ExporterKit, donors or external processes.
    static void CheckNativeExport(Document home, string dir)
    {
        var kitSetting = Environment.GetEnvironmentVariable(ExporterKit.Variable);
        Environment.SetEnvironmentVariable(ExporterKit.Variable, Path.Combine(dir, "no-kit")); // prove the path needs no kit
        try { RunNativeExport(home, dir); }
        finally { Environment.SetEnvironmentVariable(ExporterKit.Variable, kitSetting); }
    }

    static void RunNativeExport(Document home, string dir)
    {
        string before = home.Serialize();
        var sample = HomeSpec.Load(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));
        var prototype = NativeHomeExport.CreateFile(home, HomeGenerator.PrototypeProjectId);
        Check(prototype.AsSpan().SequenceEqual(HomeGenerator.CreateFile(sample, HomeGenerator.PrototypeProjectId)) &&
            Convert.ToHexString(SHA256.HashData(GdlFile.Load(prototype).Archive.ProjectEntry.ReadData(GdlLimits.Default))) == PrototypePayloadSha,
            "Home document gives the prototype project GUI Designer accepted");

        string a = ProjectId(NativeHomeExport.CreateFile(home)), b = ProjectId(NativeHomeExport.CreateFile(home));
        Check(a != b && Guid.TryParseExact(a, "D", out var ga) && ga != HomeGenerator.PrototypeProjectId &&
            ProjectId(NativeHomeExport.CreateFile(home, FixedId)) == FixedId.ToString("D"),
            "every export gets a new project GUID unless one is given");

        var baseFile = NativeHomeExport.CreateFile(home, FixedId);
        var controls = Controls(baseFile);
        Check(controls.Select(c => c.Name).SequenceEqual(["Card", "Title", "Mute", "Volume"]) &&
            controls.Select(c => c.ObjectId).SequenceEqual([101, 102, 103, 104]) &&
            controls.Select(c => c.ControlId).SequenceEqual([0, 0, 8101, 8102]) &&
            controls.Select(c => c.Z).SequenceEqual([0, 1, 2, 3]),
            "page holds Card, Title, Mute, Volume with Object IDs, Control IDs and order");
        Check(controls.Select(c => c.Rect).SequenceEqual(
            [[72, 64, 800, 320], [112, 108, 390, 56], [112, 218, 172, 66], [330, 230, 440, 40]], new RectComparer()) &&
            controls.All(c => c.CopiesAgree), "geometry in all four copies");
        var mute = controls[2];
        Check(mute.States.SequenceEqual([("Normal", "Mute", "#284266"), ("Feedback", "Muted", "#9E223D"), ("Pressed", "Mute", "#3B5780")]),
            "Mute keeps Normal, Feedback and Pressed with texts and fills");
        Check(controls[3].Range == (0, 100), "Volume range 0–100");

        // Edit 1: the editor's own move command, 1 pixel right. Only the four X copies of Mute may change.
        var moved = home.MoveLayer("mute", 1, 0);
        var movedDiff = Diff(baseFile, NativeHomeExport.CreateFile(moved, FixedId));
        Check(movedDiff.Count == 4 && movedDiff.All(d => d.Path.Contains("[Mute]") && d.Path.EndsWith("leftField") && d.Before == "112" && d.After == "113"),
            $"Mute X +1 changes only its four X copies ({string.Join("; ", movedDiff.Take(5))})");
        Check(Controls(NativeHomeExport.CreateFile(moved, FixedId))[2].Rect.SequenceEqual([113, 218, 172, 66]), "moved Mute exported from memory");

        // 05-126: what a turn changes and the export cannot write is refused by name, turned back it is the same file
        foreach (var (layer, turn, back, path) in new[] { ("volume", LayerTurn.Right, 3, "orientation"), ("volume", LayerTurn.FlipHorizontal, 1, "orientation"), ("title", LayerTurn.FlipHorizontal, 1, "textAlign") })
        {
            var turned = home.TurnLayers([layer], turn);
            string says = "";
            try { NativeHomeExport.CreateFile(turned, FixedId); }
            catch (NativeExportRefusedException refusal) { says = refusal.Reason == "Fixed" ? refusal.Message : ""; }
            for (int i = 0; i < back; i++) turned = turned.TurnLayers([layer], turn);
            Check(says.Contains(path) && NativeHomeExport.CreateFile(turned, FixedId).AsSpan().SequenceEqual(NativeHomeExport.CreateFile(home, FixedId)),
                $"{layer} after {turn}: refused, turned back it exports the same bytes ({says})");
        }
        Check(Controls(NativeHomeExport.CreateFile(home.TurnLayers(["mute"], LayerTurn.Right), FixedId))[2].Rect.SequenceEqual([165, 165, 66, 172]), "a turned button is exported in its new place");

        // Edit 2: Normal text of Mute in a separate copy (no editor command for text yet).
        var data = home.Snapshot();
        data["layers"]![2]!["states"]!["normal"]!["text"] = "Silence";
        var renamed = Document.Read(Envelope(data));
        var textDiff = Diff(baseFile, NativeHomeExport.CreateFile(renamed, FixedId));
        Check(textDiff.Count == 1 && textDiff[0].Path.Contains("[Mute]") && textDiff[0].Path.Contains("Normal") &&
            textDiff[0].Path.EndsWith("textField") && textDiff[0].Before == "Mute" && textDiff[0].After == "Silence",
            $"Mute Normal text changes only that text ({string.Join("; ", textDiff.Take(5))})");

        // 05-071: neither mark is in the file, a hidden layer is
        Check(NativeHomeExport.CreateFile(home.LockLayers(["card", "mute"], true), FixedId).AsSpan().SequenceEqual(baseFile), "a locked layer is exported byte for byte as an unlocked one");
        Check(NativeHomeExport.CreateFile(home.HideLayers(["mute"], true), FixedId).AsSpan().SequenceEqual(baseFile), "a hidden layer is exported byte for byte as a shown one");
        Check(Controls(NativeHomeExport.CreateFile(home.ReorderLayers(["card"], "volume", true), FixedId)).OrderBy(c => c.Z).Select(c => c.Name).SequenceEqual(["Title", "Mute", "Volume", "Card"]),
            "a layer raised in the list is on top in the GDL");
        Check(home.Serialize() == before, "source document unchanged by the edits and exports");

        // Data the generator cannot carry is refused, and no file appears.
        void Refuse(Document document, string why)
        {
            string target = Path.Combine(dir, $"refused-{Guid.NewGuid():N}.gdl");
            Reject(() => NativeHomeExport.ExportGdl(document, target), why);
            Check(!File.Exists(target) && Directory.GetFiles(dir, "*.tmp").Length == 0, $"no file after: {why}");
        }
        Document Edited(Action<JsonObject> edit) { var d = home.Snapshot(); edit(d); return Document.Read(Envelope(d)); }
        // 06-011: the same page in a project with links and an Offline Page switched off is the same file
        var linked = home.WithLinks([new("back", "mute", ControlEvent.Press, LinkAction.Navigate, "home")]);
        Check(NativeHomeExport.CreateFile(linked, FixedId).AsSpan().SequenceEqual(baseFile), "Home as a project with links gives the GDL of Home byte for byte");
        Refuse(linked.WithSpecialScreen(true), "an Offline Page in use");
        Refuse(linked.AddPopup("Confirm").Document, "a popup");
        Refuse(Edited(d => d["layers"]![1]!["textAlign"] = "middle-center"), "label alignment the generator cannot write");
        Refuse(Edited(d => d["layers"]![2]!["font"]!["bold"] = true), "bold font");
        Refuse(Edited(d => d["layers"]![3]!["opacity"] = 0.5), "unknown layer member");
        Refuse(Edited(d => d["layers"]![3]!["integrations"]!["extron"]!["ids"]!["controlId"] = 8101), "duplicate Control ID");
        Refuse(Edited(d => d["canvas"] = Small()), "other panel profile");
        Refuse(home.MoveLayer("volume", 900, 0), "control outside the page");
        Refuse(Edited(d => d["layers"]!.AsArray().Add(d["layers"]![2]!.DeepClone())), "second button with the same key and IDs");
        // A button that lacks its Control ID gets a free one as the project opens; the export still looks for itself
        var lacking = home.Snapshot();
        lacking["layers"]![2]!["integrations"]!["extron"]!["ids"]!.AsObject().Remove("controlId");
        Refuse(WithoutRules(Envelope(lacking)), "button without Control ID");
        Check(NativeHomeExport.CreateFile(Document.Read(Envelope(lacking)), FixedId).AsSpan().SequenceEqual(NativeHomeExport.CreateFile(home.WithProperty("mute", "integrations.extron.ids.controlId", "1"), FixedId)), "opened in Studio it has the next free one and is exported");
        // 05-112: a project opens with any number. A GDL has 16 bits for a Control ID and for the start page, where 65535
        // is the Offline Page. The Object ID of a control has 64, so a large one is written.
        Document Numbered(int at, string number, int id) => Edited(d => (at < 0 ? d["page"]! : d["layers"]![at]!)["integrations"]!["extron"]!["ids"]![number] = id);
        foreach (int id in new[] { -1, 0, 65536, 70000 })
        {
            Refuse(Numbered(2, "controlId", id), $"Control ID {id}");
            if (id <= 0) Refuse(Numbered(2, "objectId", id), $"Object ID {id} of a control");
            Refuse(Numbered(-1, "objectId", id), $"Object ID {id} of a page");
        }
        Refuse(Numbered(-1, "objectId", 65535), "the Object ID of the Offline Page on another page");
        Check(Controls(NativeHomeExport.CreateFile(Numbered(2, "controlId", 65535), FixedId)).Single(c => c.Name == "Mute").ControlId == 65535, "the largest Control ID is written");
        Check(NativeHomeExport.CreateFile(Numbered(-1, "objectId", 65534), FixedId).Length > 0, "the largest Object ID of a page is written");
        Check(Controls(NativeHomeExport.CreateFile(Numbered(2, "objectId", 70000), FixedId)).Single(c => c.Name == "Mute").ObjectId == 70000, "a large Object ID of a control is written");
        Refuse(Edited(d => d["layers"] = new JsonArray()), "empty page");
        // What the project may have since version 4
        Refuse(Edited(d => d["layers"]![2]!["integrations"]!["extron"]!["font"] = "own"), "data of Extron the export does not know");
        Check(NativeHomeExport.CreateFile(Edited(d => d["layers"]![2]!["integrations"]!["acme"] = new JsonObject { ["join"] = 7 }), FixedId).AsSpan().SequenceEqual(baseFile), "the data of another maker does not change the GDL");
        Refuse(Edited(d => d["layers"]![0]!["kind"] = "image"), "unknown control kind");

        // Writing: a new file only; an existing file and a failed move leave no partial or temporary file.
        string output = Path.Combine(dir, "Home-native.gdl");
        var result = NativeHomeExport.ExportGdl(home, output);
        Check(File.Exists(output) && result.Sha256 == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(output))) &&
            ProjectId(File.ReadAllBytes(output)) == result.ProjectId.ToString("D"), "GDL written, read back, hash and GUID reported");
        var existing = File.ReadAllBytes(output);
        Reject(() => NativeHomeExport.ExportGdl(moved, output), "native GDL overwrite");
        Check(File.ReadAllBytes(output).AsSpan().SequenceEqual(existing), "existing GDL unchanged");
        string busy = Path.Combine(dir, "busy.gdl");
        Directory.CreateDirectory(busy);
        Reject(() => NativeHomeExport.ExportGdl(home, busy), "target taken by a folder");
        Check(Directory.Exists(busy) && Directory.GetFiles(dir, "*.tmp").Length == 0, "no temporary file left");

        SaveEvidence(home, moved, renamed);
        RunWholePixels(home);
        CheckComponentExport(home, Directory.CreateDirectory(Path.Combine(dir, "component-export")).FullName);
        RunNativePages(Directory.CreateDirectory(Path.Combine(dir, "pages")).FullName);
        RunNativeLayouts(home, Directory.CreateDirectory(Path.Combine(dir, "layouts")).FullName, Edited);
    }

    // 05-110: the canvas keeps hundredths of a pixel, a GDL whole ones. The sides are rounded, not the lengths.
    static void RunWholePixels(Document home)
    {
        int[] Written(Document document, string name) => Controls(NativeHomeExport.CreateFile(document, FixedId)).Single(c => c.Name == name).Rect;
        Document With(params (string Key, PixelRect Rect)[] rects) => rects.Aggregate(home, (document, one) => document.WithRect(one.Key, one.Rect));

        var half = With(("mute", new(589.5, 100, 101, 50)));
        string before = half.Serialize();
        Check(Written(half, "Mute").SequenceEqual([590, 100, 101, 50]) && half.Serialize() == before && before.Contains("589.5"),
            "whole pixels: a control in the middle of the screen keeps its size, the project keeps its half");
        Check(Controls(NativeHomeExport.CreateFile(half, FixedId)).All(c => c.CopiesAgree), "whole pixels: all four copies of the geometry agree");
        var row = With(("card", new(0, 0, 33.33, 50)), ("title", new(33.33, 0, 33.33, 50)), ("mute", new(66.66, 0, 33.34, 50)));
        Check(Written(row, "Card").SequenceEqual([0, 0, 33, 50]) && Written(row, "Title").SequenceEqual([33, 0, 34, 50]) && Written(row, "Mute").SequenceEqual([67, 0, 33, 50]),
            "whole pixels: controls that touch still touch, the row keeps its ends");
        Check(Written(With(("mute", new(1180.4, 100, 100, 50))), "Mute").SequenceEqual([1180, 100, 100, 50]), "whole pixels: what rounds into the page is on the page");
        Reject(() => NativeHomeExport.CreateFile(With(("mute", new(1180.5, 100, 100, 50)))), "a control that rounds out of the page");

        // The window says it before the file is written, in both languages, and only when it is so
        var (ready, text) = ExportWindow.Check(half);
        Check(ready && text.Contains("whole pixels") && text.EndsWith("Mute.") && !ExportWindow.Check(home).Text.Contains("whole pixels"), $"whole pixels: the window names the control: {text}");
        Loc.Instance.Language = "ru";
        try { Check(ExportWindow.Check(row) is (true, var said) && said.Contains("целые пиксели") && said.EndsWith("Card, Title, Mute."), "whole pixels: in Russian too"); }
        finally { Loc.Instance.Language = "en"; }
        var pages = home.WithLinks([]).AddPage("Audio");
        var (far, button) = pages.Document.AddLayer(pages.Key, "button", new(10.5, 10, 100, 50));
        Check(ExportWindow.Check(far).Text.Contains("Audio · "), "whole pixels: with several pages the page is named");
        var off = home.WithLinks([]).WithSpecialScreen(true).AddLayer("offline", "label", new(0.5, 0, 300, 60)).Document.WithSpecialScreen(false);
        Check(ExportWindow.Check(off) is (true, var quiet) && !quiet.Contains("whole pixels"), "whole pixels: a page that is not exported is not named");
    }

    // 06-011: a project begun in Studio, as the user makes it: pages, their controls and the links between them.
    static void RunNativePages(string dir)
    {
        const string first = "page-1";
        var empty = Document.Create("tlp-pro-1025m", "Two rooms");
        var (audio, second) = empty.AddPage("Audio");
        (audio, string toAudio) = audio.AddLayer(first, "button", new(40, 40, 200, 80));
        (audio, _) = audio.AddLayer(first, "label", new(40, 160, 400, 60));
        (audio, string back) = audio.AddLayer(second, "button", new(40, 700, 200, 80));
        (audio, _) = audio.AddLayer(second, "slider", new(300, 300, 400, 40));
        (audio, _) = audio.AddLayer(second, "shape", new(700, 40, 300, 200));
        audio = audio.WithName("Two rooms").AddPage("Empty").Document.WithProperty(second, "background", "#111827", screen: true)
            .AddLink(toAudio, ControlEvent.Press, LinkAction.Navigate, second).Document
            .AddLink(back, ControlEvent.Release, LinkAction.Navigate, first).Document;
        string before = audio.Serialize(), output = Path.Combine(dir, "Two-rooms.gdl");

        var (ready, text) = ExportWindow.Check(audio);
        Check(ready && text.StartsWith("Pages: 3, the panel starts with Page 1 · controls: 5") && text.Contains("here there are 2"), $"a project of three pages can be exported: {text}");
        string status = ExportWindow.ExportNative(audio, output);
        var file = File.ReadAllBytes(output);
        var expected = audio.Snapshot();
        Check(Pages(file).Select(page => (page.Name, page.ObjectId, page.ControlId)).SequenceEqual(expected["pages"]!.AsArray().Select(screen =>
            (screen!["page"]!["name"]!.GetValue<string>(), screen["page"]!.Id("objectId"), screen["page"]!.Id("objectId")))),
            $"the GDL has the pages in their order with their IDs ({string.Join(", ", Pages(file))})");
        for (int page = 0; page < 3; page++)
        {
            var layers = expected["pages"]![page]!["layers"]!.AsArray();
            var controls = Controls(file, page);
            Check(controls.Select(c => (c.Name, c.ObjectId, c.ControlId)).SequenceEqual(layers.Select(l =>
                    (l!["name"]!.GetValue<string>(), l.Id("objectId"), l.FindId("controlId") ?? 0))) &&
                controls.Select(c => c.Rect).SequenceEqual(layers.Select(l => l!["rect"]!.AsArray().Select(v => v!.GetValue<int>()).ToArray()), new RectComparer()) &&
                controls.All(c => c.CopiesAgree), $"page {page + 1} holds its own {controls.Count} controls");
        }
        Check(status.Contains("Page 1 · ") && status.Contains(" · press → page Audio") && status.Contains("Audio · ") && status.Contains(" · release → page Page 1") &&
            NativeHomeExport.Links(audio) is [{ Page: "Page 1", Target: "Audio", ControlId: > 0 }, { Page: "Audio", Target: "Page 1", ControlId: > 0 }],
            $"the links are listed for the program: {status}");
        Check(audio.Serialize() == before, "the export leaves the project as it was");

        int Start(Document document)
        {
            var project = GdlFile.Load(NativeHomeExport.CreateFile(document, FixedId)).Project;
            return Convert.ToInt32(Primitive(project, project.Root["defaultPageField"]));
        }
        Check(Start(audio) == Pages(file)[0].ObjectId && Start(audio.WithStartPage(second)) == Pages(file)[1].ObjectId, "the start page of the project is the default page of the GDL");

        // 05-134: the list of screens is the list of pages in the GDL
        var (was, sorted) = (Pages(file), Pages(NativeHomeExport.CreateFile(audio.ReorderScreen(second, 0), FixedId)));
        Check(sorted.Select(page => (page.Name, page.ObjectId)).SequenceEqual(new[] { was[1], was[0], was[2] }.Select(page => (page.Name, page.ObjectId))) && Start(audio.ReorderScreen(second, 0)) == was[0].ObjectId,
            "pages in another order: the GDL follows, Object IDs and the default page stay");
        var duplicated = audio.DuplicateScreen(second).Document;
        var twin = Pages(NativeHomeExport.CreateFile(duplicated, FixedId));
        Check(twin.Count == 4 && twin[2].Name == "Audio copy" && twin.Select(page => page.ObjectId).Distinct().Count() == 4, "a copy of a page is in the GDL right after it with an Object ID of its own");
        var fewer = audio.DeleteScreen(first);
        Check(fewer.Links == 2 && Pages(NativeHomeExport.CreateFile(fewer.Document, FixedId)) is [{ Name: "Audio" } only, _] && Start(fewer.Document) == only.ObjectId, "the start page deleted: the next one is the default page of the GDL");

        void Refused(Document document, string reason, string says)
        {
            try { NativeHomeExport.CreateFile(document); Check(false, $"{says} is refused"); }
            catch (NativeExportRefusedException refusal) { Check(refusal.Reason == reason && refusal.Message.Contains(says), $"{reason}: {refusal.Message}"); }
        }
        Refused(empty, "Empty", "no controls");
        Refused(empty.AddPage("Audio").Document, "Empty", "no controls");
        Refused(audio.MoveLayer(back, 0, 60), "Outside", "Audio · ");
        Check(!text.Contains("Offline") && ExportWindow.Check(audio.WithSpecialScreen(true).AddLayer("offline", "label", new(0, 0, 300, 60)).Document.WithSpecialScreen(false)) is (true, var off) &&
            off.Contains("The Offline Page is switched off"), "controls of an Offline Page that is switched off are named, not dropped in silence");
        // A link that lost its end is not promised to the programmer
        Check(NativeHomeExport.Links(audio.WithLinks([.. audio.Behavior!.Links, new("lost", back, ControlEvent.Press, LinkAction.Navigate, "gone")])).Count == 2, "a broken link is not listed");

        var folder = Environment.GetEnvironmentVariable("EXTRON_STUDIO_NATIVE_OUT");
        if (string.IsNullOrWhiteSpace(folder)) return;
        foreach (var (name, project) in new[] {
            ("Two-rooms", audio), ("Reordered", audio.ReorderScreen(second, 0)),
            ("Duplicated", duplicated), ("Deleted", fewer.Document) })
        {
            var r = NativeHomeExport.ExportGdl(project, Path.Combine(folder, name + ".gdl"));
            Console.WriteLine($"SAVED {r.Path} {r.ProjectId} {r.Sha256} {r.Controls} controls");
        }
    }

    // 05-001: the Export window's own path, for one-page layouts of any number and order of controls, with no kit.
    static void RunNativeLayouts(Document home, string dir, Func<Action<JsonObject>, Document> edited)
    {
        Check(ExporterKit.Find(out _) is null, "layouts are exported while no ExporterKit can be found");
        var window = new ExportWindow(home, Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));
        window.Measure(new System.Windows.Size(760, 640));
        Check(((System.Windows.Controls.Button)window.FindName("NativeGdl")).IsEnabled &&
            !((System.Windows.Controls.Border)window.FindName("KitSection")).IsEnabled,
            "Export window: independent GDL available, ExporterKit part off without the kit");
        window.Close();

        var twoMutes = home.DuplicateLayer("mute").Document;
        var mixed = home.DuplicateLayer("volume").Document.DuplicateLayer("title").Document
            .ReorderLayer("volume-2", "card", above: false).MoveLayer("volume-2", 0, 400)
            .MoveLayer("title-2", 0, 500).MoveLayer("mute", 0, 400).ReorderLayer("mute", "volume-2", above: false);
        var layouts = new (string Name, Document Document)[]
        {
            ("Home-two-mutes", twoMutes),
            ("Home-reordered", home.ReorderLayer("card", "volume", above: true).ReorderLayer("title", "mute", above: true)),
            ("Mute-only", home.DeleteLayer("card").DeleteLayer("title").DeleteLayer("volume")),
            ("Title-only", home.DeleteLayer("card").DeleteLayer("mute").DeleteLayer("volume")),
            ("Mixed-six", mixed),
        };
        foreach (var (name, document) in layouts)
        {
            var (ready, text) = ExportWindow.Check(document);
            Check(ready, $"{name}: the window is ready to export ({text})");
            string output = Path.Combine(dir, name + ".gdl");
            string status = ExportWindow.ExportNative(document, output);
            var expected = document.Snapshot()["layers"]!.AsArray().Select(l => l!.AsObject()).ToList();
            var controls = Controls(File.ReadAllBytes(output));
            Check(status.Contains(output) &&
                controls.Select(c => c.Name).SequenceEqual(expected.Select(l => l["name"]!.GetValue<string>())) &&
                controls.Select(c => c.ObjectId).SequenceEqual(expected.Select(l => l.Id("objectId"))) &&
                controls.Select(c => c.ControlId).SequenceEqual(expected.Select(l => l.FindId("controlId") ?? 0)) &&
                controls.Select(c => c.Z).SequenceEqual(Enumerable.Range(0, expected.Count)) &&
                controls.Select(c => c.Rect).SequenceEqual(expected.Select(l => l["rect"]!.AsArray().Select(v => v!.GetValue<int>()).ToArray()), new RectComparer()) &&
                controls.All(c => c.CopiesAgree),
                $"{name}: {string.Join(", ", controls.Select(c => c.Name))} in document order with IDs, z and geometry");
            for (int i = 0; i < expected.Count; i++)
            {
                if (expected[i]["states"] is JsonObject states)
                    Check(controls[i].States.SequenceEqual(new[] { "normal", "feedback", "pressed" }.Select(r =>
                        (states[r]!["name"]!.GetValue<string>(), states[r]!["text"]!.GetValue<string>(), states[r]!["fill"]!.GetValue<string>()))),
                        $"{name}: {controls[i].Name} keeps its three states");
                if (expected[i]["kind"]!.GetValue<string>() == "slider")
                    Check(controls[i].Range == (expected[i]["min"]!.GetValue<double>(), expected[i]["max"]!.GetValue<double>()),
                        $"{name}: {controls[i].Name} keeps its range");
            }
        }
        var copy = Controls(File.ReadAllBytes(Path.Combine(dir, "Home-two-mutes.gdl")))[3];
        Check(copy is { Name: "Mute copy", ObjectId: 105, ControlId: 8103, Z: 3 } && copy.Rect.SequenceEqual([124, 230, 172, 66]),
            "Duplicate Mute: the copy follows Mute with new Object ID 105, Control ID 8103 and 12 px offset");

        // Refusals as the user reads them, in Russian; nothing is written.
        Loc.Instance.Language = "ru";
        try
        {
            void Refused(Document document, string expected, string why)
            {
                var (ready, text) = ExportWindow.Check(document);
                string output = Path.Combine(dir, $"refused-{Guid.NewGuid():N}.gdl");
                string status = "";
                try { status = ExportWindow.ExportNative(document, output); }
                catch (NativeExportRefusedException refusal) { status = ExportWindow.Explain(refusal); }
                Check(!ready && text.StartsWith("Экспорт остановлен, ничего не записано.") && text.Contains(expected) && status.Contains(expected) &&
                    !File.Exists(output) && Directory.GetFiles(dir, "*.tmp").Length == 0, $"{why}: «{text}»");
            }
            Refused(edited(d => d["layers"]![2]!["font"]!["bold"] = true), "Mute: жирный шрифт пока не переносится в GDL", "bold Mute");
            Refused(edited(d => d["layers"] = new JsonArray()), "В проекте нет ни одного контрола", "empty page");
            Refused(edited(d => d["canvas"] = Small()), "только TLP Pro 1025M, а проект сделан для tlp-pro-300m-portrait", "other profile");
            Refused(edited(d => d["layers"]![3]!["opacity"] = 0.5), "Volume: opacity не попадёт в GDL", "unknown member");
            Refused(edited(d => d["layers"]![1]!["textAlign"] = "middle-center"),
                "Title: выравнивание текста — middle-center, а экспорт пока умеет записать только middle-left", "label alignment");
            Refused(edited(d => d["layers"]![0]!["kind"] = "image"), "Card: тип контрола image пока не экспортируется", "unknown kind");
            Refused(twoMutes.MoveLayer("mute-2", 0, 600), "Mute copy: [124, 830, 172 × 66] выходит за пределы страницы", "copy moved off the page");
            Refused(edited(d => d["layers"]![3]!["integrations"]!["extron"]!["ids"]!["controlId"] = 8101), "Volume: Control ID 8101 уже занят", "duplicate Control ID");
            var lacking = home.Snapshot();
            lacking["layers"]![2]!["integrations"]!["extron"]!["ids"]!.AsObject().Remove("controlId");
            Refused(WithoutRules(Envelope(lacking)), "Mute: кнопке и ползунку нужен Control ID", "button without Control ID");
            Refused(edited(d => d["layers"]![2]!["integrations"]!["extron"]!["ids"]!["controlId"] = 70000), "Mute: Control ID должен быть целым числом от 1 до 65535, а сейчас 70000", "Control ID out of range");
            Refused(edited(d => d["page"]!["integrations"]!["extron"]!["ids"]!["objectId"] = 65535), "Home: Object ID должен быть целым числом от 1 до 65534, а сейчас 65535", "Object ID of the Offline Page");
            var linked = home.WithLinks([new("back", "mute", ControlEvent.Press, LinkAction.Navigate, "home")]);
            Refused(linked.AddPopup("Confirm").Document, "Popup пока не экспортируются: Confirm", "a popup");
            Refused(linked.WithSpecialScreen(true), "Offline Page пока не экспортируется", "an Offline Page");

            string taken = Path.Combine(dir, "Home-two-mutes.gdl");
            var bytes = File.ReadAllBytes(taken);
            string message = "";
            try { ExportWindow.ExportNative(home, taken); }
            catch (NativeExportRefusedException refusal) { message = ExportWindow.Explain(refusal); }
            Check(message.StartsWith("Файл уже существует и не изменён") && File.ReadAllBytes(taken).AsSpan().SequenceEqual(bytes),
                "existing GDL: refused in Russian and left unchanged");
        }
        finally { Loc.Instance.Language = "en"; }

        // EXTRON_STUDIO_NATIVE_OUT: keep the layouts for the GUI Designer check too.
        var folder = Environment.GetEnvironmentVariable("EXTRON_STUDIO_NATIVE_OUT");
        if (string.IsNullOrWhiteSpace(folder)) return;
        foreach (var (name, document) in layouts)
        {
            var r = NativeHomeExport.ExportGdl(document, Path.Combine(folder, name + ".gdl"));
            Console.WriteLine($"SAVED {r.Path} {r.ProjectId} {r.Sha256} {r.Controls} controls");
        }
    }

    // EXTRON_STUDIO_NATIVE_OUT=<folder>: keep the three files for the GUI Designer check (never overwrites).
    static void SaveEvidence(Document home, Document moved, Document renamed)
    {
        var folder = Environment.GetEnvironmentVariable("EXTRON_STUDIO_NATIVE_OUT");
        if (string.IsNullOrWhiteSpace(folder)) return;
        Directory.CreateDirectory(folder);
        foreach (var (name, document) in new[] { ("Home", home), ("Home-mute-x113", moved), ("Home-mute-text", renamed) })
        {
            var r = NativeHomeExport.ExportGdl(document, Path.Combine(folder, name + ".gdl"));
            Console.WriteLine($"SAVED {r.Path} {r.ProjectId} {r.Sha256}");
        }
    }

    static JsonObject Small() => new() { ["width"] = 320, ["height"] = 480, ["preset"] = "tlp-pro-300m-portrait" };

    sealed record NativeControl(string Name, int ObjectId, int ControlId, int Z, int[] Rect, bool CopiesAgree,
        List<(string Name, string Text, string Fill)> States, (double Min, double Max)? Range);

    sealed class RectComparer : IEqualityComparer<int[]>
    {
        public bool Equals(int[]? x, int[]? y) => x!.SequenceEqual(y!);
        public int GetHashCode(int[] obj) => obj.Length;
    }

    static string ProjectId(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        return doc.String(doc.Root["idField"])!;
    }

    static object Primitive(NrbfDocument doc, NrbfValue value) => doc.Resolve(value) switch
    {
        NrbfPrimitive p => p.Value,
        NrbfPrimitiveTyped t => t.Value.Value,
        NrbfString s => s.Value,
        var v => throw new InvalidDataException($"expected a value, found {v}"),
    };

    static IEnumerable<NrbfClass> Items(NrbfDocument doc, NrbfValue list) =>
        doc.Array(doc.Class(list)!["_items"])!.Items!.Select(doc.Resolve).OfType<NrbfClass>()
            .Take(Convert.ToInt32(Primitive(doc, doc.Class(list)!["_size"])));

    static List<(string Name, int ObjectId, int ControlId)> Pages(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        return [.. Items(doc, doc.Root["pagesField"]).Select(page => (doc.String(page["PBControlBase+nameField"])!,
            Convert.ToInt32(Primitive(doc, page["PBControlBase+idField"])), Convert.ToInt32(Primitive(doc, page["PBControlBase+userIdField"]))))];
    }

    static List<NativeControl> Controls(byte[] file, int number = 0)
    {
        var doc = GdlFile.Load(file).Project;
        var page = Items(doc, doc.Root["pagesField"]).ElementAt(number);
        return Items(doc, page["controlsField"]).Select(c =>
        {
            int Int(string member) => Convert.ToInt32(Primitive(doc, c[member]));
            int[] Rect(string prefix) => [Int(prefix + "leftField"), Int(prefix + "topField"), Int(prefix + "widthField"), Int(prefix + "heightField")];
            var rects = new[] { "", "PBControl+", "PBControlBase+", "PBDrawObject+" }.Select(Rect).ToList();
            var states = Items(doc, doc.Class(c["PBControlBase+statesField"])!["mItems"]).Select(s =>
            {
                var fill = doc.Class(doc.Class(s["borderFillColorField"])!["valueField"])!;
                long argb = Convert.ToInt64(Primitive(doc, fill["value"]));
                return (doc.String(s["nameField"])!, doc.String(s["textField"])!, $"#{argb & 0xFFFFFF:X6}");
            }).ToList();
            (double, double)? range = c.Has("minValueField")
                ? (Convert.ToDouble(Primitive(doc, c["minValueField"])), Convert.ToDouble(Primitive(doc, c["maxValueField"]))) : null;
            return new NativeControl(doc.String(c["PBControlBase+nameField"])!, Int("PBControlBase+idField"), Int("PBControlBase+userIdField"),
                Int("PBControl+zOrderField"), rects[0], rects.All(r => r.SequenceEqual(rects[0])), states, range);
        }).ToList();
    }

    sealed record FieldChange(string Path, string Before, string After)
    {
        public override string ToString() => $"{Path}: {Before} → {After}";
    }

    // Every primitive and string reachable from the project root, by member path; controls and states named.
    static Dictionary<string, string> Flatten(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var seen = new HashSet<int>();
        void Visit(NrbfValue value, string path)
        {
            var resolved = doc.Resolve(value);
            switch (resolved)
            {
                case NrbfPrimitive p: values[path] = Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture)!; break;
                case NrbfPrimitiveTyped t: values[path] = Convert.ToString(t.Value.Value, System.Globalization.CultureInfo.InvariantCulture)!; break;
                case NrbfString s: values[path] = s.Value; break;
                case NrbfArray a when seen.Add(a.Id):
                    if (a.PrimitiveData is { } bytes) values[path] = Convert.ToHexString(bytes);
                    for (int i = 0; a.Items is { } items && i < items.Count; i++) Visit(items[i], $"{path}[{i}]");
                    break;
                case NrbfClass c when seen.Add(c.Id):
                    string label = c.Has("PBControlBase+nameField") || c.Has("nameField")
                        ? $"[{doc.String(c.Has("PBControlBase+nameField") ? c["PBControlBase+nameField"] : c["nameField"])}]" : "";
                    for (int i = 0; i < c.Values.Length; i++) Visit(c.Values[i], $"{path}{label}.{c.Metadata.MemberNames[i]}");
                    break;
            }
        }
        Visit(doc.Root, "project");
        return values;
    }

    static List<FieldChange> Diff(byte[] before, byte[] after)
    {
        var a = Flatten(before);
        var b = Flatten(after);
        return a.Keys.Union(b.Keys).Where(k => !a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y)
            .Select(k => new FieldChange(k, a.GetValueOrDefault(k, "∅"), b.GetValueOrDefault(k, "∅"))).ToList();
    }
}

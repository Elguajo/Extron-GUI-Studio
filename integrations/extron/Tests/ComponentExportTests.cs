using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Extron.Studio.Export;

internal static partial class Program
{
    // 05-116: the Studio edition keeps component definitions editable and exports the effective button values.
    static void CheckComponentExport(Document home, string dir)
    {
        const string first = "open-audio", second = "audio-home", blue = "#2458CE", green = "#008855";
        string path = Path.Combine(dir, "Room-components.sgdl"), copyPath = Path.Combine(dir, "Room-components-copy.sgdl");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Samples", "Room-components.sgdl"), path);
        byte[] original = File.ReadAllBytes(path);
        using var project = ProjectFile.Open(path);
        var initial = project.Saved;
        var links = new[] { new VisualLink("to-audio", first, ControlEvent.Press, LinkAction.Navigate, "audio"), new VisualLink("to-home", second, ControlEvent.Press, LinkAction.Navigate, "home") };
        static JsonObject Layer(Document doc, string key) => doc.Snapshot()["pages"]!.AsArray()
            .SelectMany(page => page!["layers"]!.AsArray()).Select(layer => layer!.AsObject()).Single(layer => layer["key"]!.GetValue<string>() == key);
        static (int ObjectId, int ControlId) Ids(JsonObject layer) => (layer.Id("objectId"), layer.Id("controlId"));
        Check(initial.Preset == "tlp-pro-1025m" && initial.Size == new CanvasSize(1280, 800) &&
            initial.Serialize() == ProjectFile.Peek(path).Serialize() && initial.Behavior!.Links.SequenceEqual(links), "component SGDL: Studio opens the fixture with both links and its actual panel preset");
        string packed = Path.Combine(dir, "Room-packed.sgdl");
        File.WriteAllBytes(packed, Pack(("project.json", original)));
        using (var file = ProjectFile.Open(packed))
            Check(file.Packed && file.Saved.Serialize() == initial.Serialize() && file.Saved.Preset == initial.Preset, "component SGDL: packed in a ZIP it is the same project, with its IDs, links and panel");
        var session = new EditorSession(initial);
        Check(session.RectOf(first).X == 112.25 && session.RectOf(second).X == 112.25, "component SGDL: the editor keeps fractional geometry");

        void Identity(Document doc, string message) => Check(Ids(Layer(doc, first)) == (116, 8110) && Ids(Layer(doc, second)) == (121, 8112) &&
            doc.Behavior!.Links.SequenceEqual(links), message);
        Identity(initial, "component SGDL: the fixture holds both assigned Object and Control IDs");
        var history = new EditHistory(initial);
        history.Apply(doc => doc.WithBindingTarget("example", "audio-action", second));
        Identity(history.Current, "component SGDL: retargeting a binding preserves IDs and navigation");
        Check(history.Undo() && history.Current.Bindings.Single().Target == first && history.Redo() &&
            history.Current.Bindings.Single().Target == second, "component SGDL: undo and redo retarget the binding alone");
        history.Apply(doc => doc.WithStyleFill("primary", green));
        Identity(history.Current, "component SGDL: changing the shared style keeps IDs and transitions");
        history.Apply(doc => doc.WithComponentText("nav-button", "Back"));
        history.Apply(doc => doc.WithInstanceText(first, ""));
        Identity(history.Current, "component SGDL: a local empty text override keeps IDs and transitions");
        Check(history.Undo(), "component SGDL: undo empty text override");
        history.Apply(doc => doc.WithInstanceText(first, null));
        Identity(history.Current, "component SGDL: resetting an override keeps IDs and transitions");
        Check(history.Undo() && history.Redo() && history.Undo(), "component SGDL: undo, redo and undo the reset");
        var edited = history.Current;
        Identity(edited, "component SGDL: history restores the same IDs and links");
        var duplicate = edited.DuplicateLayer(first);
        var newIds = Ids(Layer(duplicate.Document, duplicate.Key));
        Check(newIds.ObjectId > 0 && newIds.ControlId > 0 && newIds.ObjectId is not (116 or 121) && newIds.ControlId is not (8110 or 8112) &&
            Ids(Layer(duplicate.Document, first)) == (116, 8110) && Ids(Layer(duplicate.Document, second)) == (121, 8112) &&
            duplicate.Document.Behavior!.Links.Any(l => l.Source == duplicate.Key && l.Target == "audio"), "component SGDL: a duplicated instance gets new IDs and its own transition");
        project.SaveCopy(edited, copyPath).Dispose();
        using var reopened = ProjectFile.Open(copyPath);
        Identity(reopened.Saved, "component SGDL: reopening a saved copy keeps both pairs of IDs and transitions");
        var saved = JsonNode.Parse(File.ReadAllText(copyPath))!;
        Check(reopened.Saved.Bindings.Single().Target == second &&
            saved["integrations"]!["example"]!["bindings"]![0]!["data"]!["channel"]!.GetValue<int>() == 7,
            "component SGDL: the copy keeps the new target and original vendor data");
        Check(saved["schema"]!.GetValue<string>() == "jilo/5" && saved["library"]!["styles"]![0]!["fill"]!.GetValue<string>() == green &&
            saved["library"]!["components"]![0]!["properties"]!["text"]!.GetValue<string>() == "Back" &&
            saved["document"]!["pages"]![0]!["layers"]![0]!["overrides"]!["text"]!.GetValue<string>() == "Audio" &&
            saved["document"]!["pages"]![1]!["layers"]![0]!["overrides"]?["text"] is null && File.ReadAllBytes(path).SequenceEqual(original),
            "component SGDL: the save copy keeps inheritance, the original override and the source bytes");

        static void ExportEquivalent(Document doc, string firstText, string secondText, string fill)
        {
            // Build the reference as ordinary v4 buttons. Their identities, geometry and non-inherited fields are shared,
            // while the expected text and fill are supplied independently of the component resolver.
            var ordinary = doc.Snapshot();
            for (int page = 0; page < 2; page++)
            {
                var layer = ordinary["pages"]![page]!["layers"]![0]!.AsObject();
                layer.Remove("component");
                layer.Remove("overrides");
                foreach (var (_, state) in layer["states"]!.AsObject())
                {
                    state!["text"] = page == 0 ? firstText : secondText;
                    state["fill"] = fill;
                }
            }
            var reference = Document.Read(Envelope(ordinary));
            byte[] actual = NativeHomeExport.CreateFile(doc, FixedId), expected = NativeHomeExport.CreateFile(reference, FixedId);
            var difference = Diff(expected, actual);
            Check(difference.Count == 0, $"component GDL: every decoded field matches ordinary buttons ({string.Join(", ", difference.Take(3))})");
            var a = Controls(actual, 0).Single();
            var b = Controls(actual, 1).Single();
            Check((a.ObjectId, a.ControlId) == (116, 8110) && (b.ObjectId, b.ControlId) == (121, 8112) &&
                a.Rect.SequenceEqual([112, 80, 160, 48]) && b.Rect.SequenceEqual([112, 80, 160, 48]) && a.CopiesAgree && b.CopiesAgree &&
                a.States.All(s => s.Item2 == firstText && s.Item3 == fill) && b.States.All(s => s.Item2 == secondText && s.Item3 == fill),
                "component GDL: parsed controls contain effective text, fill, exact IDs and rounded geometry in every copy");
            Check(NativeHomeExport.Links(doc).SequenceEqual(new[]
            {
                new LinkToProgram("Home", a.Name, 8110, ControlEvent.Press, "Audio"),
                new LinkToProgram("Audio", b.Name, 8112, ControlEvent.Press, "Home")
            }), "component GDL: LinkToProgram lists target pages with the exported Control IDs");
        }
        ExportEquivalent(initial, "Audio", "Home", blue);
        ExportEquivalent(reopened.Saved, "Audio", "Back", green);
        ExportEquivalent(edited.WithInstanceText(first, null), "Back", "Back", green);

        var lacking = JsonNode.Parse(File.ReadAllText(path))!;
        lacking["document"]!["pages"]![0]!["layers"]![0]!["integrations"]!["extron"]!["ids"]!.AsObject().Remove("controlId");
        lacking["document"]!["pages"]![1]!["layers"]![0]!["integrations"]!["extron"]!["ids"]!.AsObject().Remove("objectId");
        string lackingPath = Path.Combine(dir, "Room-components-needs-ids.sgdl");
        File.WriteAllText(lackingPath, lacking.ToJsonString());
        byte[] lackingBytes = File.ReadAllBytes(lackingPath);
        using var assigned = ProjectFile.Open(lackingPath);
        var firstAssigned = Ids(Layer(assigned.Saved, first));
        var secondAssigned = Ids(Layer(assigned.Saved, second));
        Check(firstAssigned.ObjectId == 116 && firstAssigned.ControlId > 0 && firstAssigned.ControlId != 8112 &&
            secondAssigned.ControlId == 8112 && secondAssigned.ObjectId > 0 && secondAssigned.ObjectId != 116 &&
            assigned.Saved.Serialize() == ProjectFile.Peek(lackingPath).Serialize() && File.ReadAllBytes(lackingPath).SequenceEqual(lackingBytes),
            "component SGDL: Studio assigns only missing numbers deterministically without editing the source file");
        byte[] assignedGdl = NativeHomeExport.CreateFile(assigned.Saved, FixedId);
        Check(Controls(assignedGdl, 0).Single().ControlId == firstAssigned.ControlId && Controls(assignedGdl, 1).Single().ObjectId == secondAssigned.ObjectId,
            "component GDL: assigned IDs reach the exported controls");

        var unsupported = JsonNode.Parse(File.ReadAllText(path))!;
        unsupported["document"]!["pages"]![0]!["layers"]![0]!["opacity"] = 0.5;
        string unsupportedPath = Path.Combine(dir, "Room-components-unsupported.sgdl");
        File.WriteAllText(unsupportedPath, unsupported.ToJsonString());
        byte[] unsupportedBytes = File.ReadAllBytes(unsupportedPath);
        using var unsupportedProject = ProjectFile.Open(unsupportedPath);
        string rejectedCopy = Path.Combine(dir, "Room-components-refused.gdl");
        var bound = initial.AddBinding("extron", 1, "test", first, new JsonObject());
        Reject(() => NativeHomeExport.ExportGdl(bound, rejectedCopy), "component GDL: refuse unsupported Extron bindings");
        string package = Path.Combine(dir, "Room-refused.exui");
        string target = home.Snapshot()["layers"]![0]!["key"]!.GetValue<string>();
        var single = home.AsJilo5().AddBinding("extron", 1, "test", target, new JsonObject());
        Reject(() => StudioExporter.ExportExui(single, package), "EXUI: refuse unsupported Extron bindings");
        Check(!File.Exists(package) && !File.Exists(rejectedCopy), "Extron binding refusal writes neither export");
        Reject(() => NativeHomeExport.ExportGdl(unsupportedProject.Saved, rejectedCopy), "component GDL: unsupported instance fields refuse export");
        Check(!File.Exists(rejectedCopy) && File.ReadAllBytes(unsupportedPath).SequenceEqual(unsupportedBytes), "component GDL: a refused export leaves project bytes untouched and writes no GDL");
        string unsupportedProjectCopy = Path.Combine(dir, "Room-components-unsupported-copy.sgdl");
        unsupportedProject.SaveCopy(unsupportedProject.Saved, unsupportedProjectCopy).Dispose();
        Check(JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(unsupportedProjectCopy))!["document"]!["pages"]![0]!["layers"]![0]!["opacity"], JsonValue.Create(0.5)),
            "component SGDL: the project copy retains fields unsupported by GDL export");
    }
}

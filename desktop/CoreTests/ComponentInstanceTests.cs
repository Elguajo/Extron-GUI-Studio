using System.IO;
using System.Text.Json.Nodes;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

// 05-116, stage 05, step 11: the example with inherited button properties in docs/format/JILO_PROJECT.ru.md.
internal static partial class Program
{
    private const string ComponentInstanceFixture = """
            {
              "schema": "jilo/5",
              "metadata": { "name": "Room" },
              "library": {
                "assets": [],
                "styles": [{ "key": "primary", "fill": "#2458CE" }],
                "components": [{ "key": "nav-button", "kind": "button", "style": "primary", "properties": { "text": "Home" } }]
              },
              "document": {
                "canvas": { "width": 1366, "height": 768 },
                "startPage": "home",
                "pages": [
                  { "page": { "key": "home", "name": "Home" }, "layers": [
                    { "key": "open-audio", "component": "nav-button", "rect": [112.25, 80, 160, 48], "overrides": { "text": "Audio" } }
                  ] },
                  { "page": { "key": "audio", "name": "Audio" }, "layers": [
                    { "key": "audio-home", "component": "nav-button", "rect": [112.25, 80, 160, 48] }
                  ] }
                ],
                "popups": [],
                "links": [
                  { "key": "to-audio", "source": "open-audio", "event": "press", "action": "navigate", "target": "audio" },
                  { "key": "to-home", "source": "audio-home", "event": "press", "action": "navigate", "target": "home" }
                ]
              }
            }
            """;

    static void CheckComponentInstances(string root)
    {
        const string fixture = ComponentInstanceFixture;
        const string homeButton = "open-audio", audioButton = "audio-home";
        const string blue = "#2458CE", green = "#008855", orange = "#FF8800";
        var blank = Document.Create(new CanvasSize(1366, 768), "Room").AsJilo5();
        var built = blank.AddStyle("primary", blue).AddButtonComponent("nav-button", "primary", "Home");
        var inserted = built.AddInstance("page-1", "nav-button", new PixelRect(112.25, 80, 160, 48));
        var fresh = new EditorSession(Document.Read(inserted.Document.Serialize()));
        Check(Value(fresh, inserted.Key, "text") == "Home" && Value(fresh, inserted.Key, "fill") == blue &&
            fresh.RectOf(inserted.Key).X == 112.25 && JsonNode.Parse(blank.Serialize())!["library"]!["styles"] is null,
            "component instances: build a library and insert an instance without modifying the original");
        static string Value(EditorSession session, string layer, string field) =>
            session.Layer(layer)!.Data["states"]!["normal"]![field]!.GetValue<string>();
        static void CheckAppearance(Document doc, string homeText, string audioText, string homeFill, string audioFill, string message)
        {
            var view = new EditorSession(doc);
            Check(view.Layer(homeButton)!.Kind == "button" && view.Layer(audioButton)!.Kind == "button" &&
                Value(view, homeButton, "text") == homeText && Value(view, audioButton, "text") == audioText &&
                Value(view, homeButton, "fill") == homeFill && Value(view, audioButton, "fill") == audioFill, message);
        }
        static void CheckNavigation(Document doc)
        {
            var session = new EditorSession(doc);
            session.StartTry();
            session.TryPress(120, 90);
            Check(session.TryPage == "audio", "component instances: Try follows the Home button's transition");
            session.TryRelease();
            session.TryPress(120, 90);
            Check(session.TryPage == "home", "component instances: Try follows the Audio button's transition back");
            session.StopTry();
        }

        string path = Path.Combine(root, "Room-components.jilo"), copyPath = Path.Combine(root, "Room-components-copy.jilo");
        File.WriteAllText(path, fixture);
        byte[] original = File.ReadAllBytes(path);
        using var file = ProjectFile.Open(path);
        var opened = file.Saved;
        Check(ProjectFile.Peek(path).Serialize() == opened.Serialize(), "component instances: Open and Peek return the same project");
        CheckAppearance(opened, "Audio", "Home", blue, blue, "component instances: override and inherited defaults resolve on both buttons");
        CheckNavigation(opened);
        var renamed = opened.WithProperty("audio", "name", "Sound", screen: true);
        CheckNavigation(renamed);

        var history = new EditHistory(renamed);
        var packed = new EditHistory(renamed, null, 0);
        packed.Apply(doc => doc.WithStyleFill("primary", green));
        packed.Apply(doc => doc.WithComponentText("nav-button", "Exit"));
        Check(packed.Undo() && packed.Undo() && packed.Current.Serialize() == renamed.Serialize() &&
            packed.Redo() && packed.Redo(), "component instances: packed history restores library and overrides");
        CheckAppearance(packed.Current, "Audio", "Exit", green, green, "component instances: redo restores edited library");
        history.Apply(doc => doc.WithStyleFill("primary", green));
        CheckAppearance(history.Current, "Audio", "Home", green, green, "component instances: changing a shared style affects both buttons");
        if (Draws)
        {
            foreach (var (version, color) in new[] { (opened, blue), (history.Current, green) })
            {
                var session = new EditorSession(version);
                foreach (var screen in session.Screens)
                {
                    using var bitmap = new SKBitmap(session.Size.Width, session.Size.Height);
                    using (var canvas = new SKCanvas(bitmap)) CanvasRenderer.DrawScreen(canvas, session, screen, session.Size);
                    Check(bitmap.GetPixel(192, 85) == SKColor.Parse(color),
                        $"component instances: canvas draws {screen.Key} with inherited {color}");
                }
            }
        }
        history.Apply(doc => doc.WithComponentText("nav-button", "Назад"));
        CheckAppearance(history.Current, "Audio", "Назад", green, green, "component instances: a text override survives a component text change");
        history.Apply(doc => doc.WithInstanceText(homeButton, ""));
        CheckAppearance(history.Current, "", "Назад", green, green, "component instances: an empty string is a local text override");
        var empty = JsonNode.Parse(history.Current.Serialize())!;
        Check(empty["document"]!["pages"]![0]!["layers"]![0]!["overrides"]!["text"]!.GetValue<string>() == "", "component instances: an empty text override is written explicitly");
        Check(history.Undo(), "component instances: undo the empty override");
        history.Apply(doc => doc.WithInstanceText(homeButton, null));
        CheckAppearance(history.Current, "Назад", "Назад", green, green, "component instances: resetting the text inherits the template again");
        var reset = JsonNode.Parse(history.Current.Serialize())!;
        Check(reset["document"]!["pages"]![0]!["layers"]![0]!["overrides"]?["text"] is null, "component instances: reset removes the text override on disk");
        Check(history.Undo(), "component instances: undo the reset");
        CheckAppearance(history.Current, "Audio", "Назад", green, green, "component instances: undo restores the local text override");
        Check(history.Redo(), "component instances: redo the reset");
        CheckAppearance(history.Current, "Назад", "Назад", green, green, "component instances: redo restores inheritance");
        Check(history.Undo(), "component instances: restore the intended copy state");
        var localFill = history.Current.WithInstanceFill(audioButton, orange);
        CheckAppearance(localFill, "Audio", "Назад", green, orange, "component instances: a fill override is local to its instance");
        CheckAppearance(localFill.WithStyleFill("primary", blue), "Audio", "Назад", blue, orange, "component instances: a later shared fill change preserves the local fill override");
        CheckAppearance(localFill.WithInstanceFill(audioButton, null), "Audio", "Назад", green, green, "component instances: clearing the instance fill inherits the style");

        var edited = history.Current;
        file.SaveCopy(edited, copyPath).Dispose();
        Check(File.ReadAllBytes(path).SequenceEqual(original), "component instances: save a copy without touching the original");
        var written = JsonNode.Parse(File.ReadAllText(copyPath))!;
        var library = written["library"]!;
        Check(written["schema"]!.GetValue<string>() == "jilo/5" && library["styles"]![0]!["key"]!.GetValue<string>() == "primary" &&
            library["styles"]![0]!["fill"]!.GetValue<string>() == green && library["components"]![0]!["key"]!.GetValue<string>() == "nav-button" &&
            library["components"]![0]!["style"]!.GetValue<string>() == "primary" && library["components"]![0]!["properties"]!["text"]!.GetValue<string>() == "Назад",
            "component instances: changed style and component remain in the library");
        var pages = written["document"]!["pages"]!;
        var first = pages[0]!["layers"]![0]!;
        var second = pages[1]!["layers"]![0]!;
        var expectedFirst = JsonNode.Parse("""{"key":"open-audio","component":"nav-button","rect":[112.25,80,160,48],"overrides":{"text":"Audio"}}""");
        var expectedSecond = JsonNode.Parse("""{"key":"audio-home","component":"nav-button","rect":[112.25,80,160,48]}""");
        Check(JsonNode.DeepEquals(first, expectedFirst) && JsonNode.DeepEquals(second, expectedSecond),
            "component instances: save references and actual overrides without computed properties or states");
        using var reopened = ProjectFile.Open(copyPath);
        CheckAppearance(reopened.Saved, "Audio", "Назад", green, green, "component instances: the copy resolves the shared properties and local overrides again");
        var view = new EditorSession(reopened.Saved);
        Check(view.RectOf(homeButton).X == 112.25 && view.RectOf(audioButton).X == 112.25 && reopened.Saved.Size == new CanvasSize(1366, 768) &&
            pages[1]!["page"]!["name"]!.GetValue<string>() == "Sound", "component instances: fractional coordinates, canvas and renamed screen survive copy");
        CheckNavigation(reopened.Saved);

        string draftPath = Path.Combine(root, "Room-components-draft.jilo");
        using (var draft = ProjectFile.Create(draftPath, opened)) draft.KeepDraft(edited);
        using (var recovery = ProjectFile.Open(draftPath))
        {
            var recovered = recovery.Recovered.Single().Document;
            CheckAppearance(recovered, "Audio", "Назад", green, green, "component instances: a recovered draft resolves the edited templates and overrides");
            Check(JsonNode.DeepEquals(JsonNode.Parse(recovered.Serialize()), written), "component instances: recovered library and instances match the saved copy");
            recovery.Save(recovered);
            recovery.DiscardRecovered();
        }
        CheckAppearance(ProjectFile.Peek(draftPath), "Audio", "Назад", green, green, "component instances: save a recovered draft in place");

        void Invalid(Action<JsonNode> mutate, string message)
        {
            var broken = JsonNode.Parse(fixture)!;
            mutate(broken);
            string brokenPath = Path.Combine(root, "Room-components-invalid.jilo");
            File.WriteAllText(brokenPath, broken.ToJsonString());
            byte[] bytes = File.ReadAllBytes(brokenPath);
            Reject(() => ProjectFile.Open(brokenPath).Dispose(), message);
            Reject(() => ProjectFile.Peek(brokenPath), message + " through Peek");
            Check(File.ReadAllBytes(brokenPath).SequenceEqual(bytes), message + " leaves the file untouched");
        }
        Invalid(doc => doc["document"]!["pages"]![0]!["layers"]![0]!["component"] = "missing", "component instances: missing component");
        Invalid(doc => doc["library"]!["components"]![0]!["style"] = "missing", "component instances: missing style");
        Invalid(doc => doc["library"]!["components"]!.AsArray().Add(doc["library"]!["components"]![0]!.DeepClone()), "component instances: duplicate component key");
        Invalid(doc => doc["library"]!["styles"]!.AsArray().Add(doc["library"]!["styles"]![0]!.DeepClone()), "component instances: duplicate style key");
        Invalid(doc => doc["document"]!["pages"]![1]!["layers"]![0]!["key"] = homeButton, "component instances: duplicate instance key");
        Invalid(doc => doc["document"]!["pages"]![0]!["layers"]![0]!["overrides"]!["text"] = 123, "component instances: invalid text override type");
    }
}

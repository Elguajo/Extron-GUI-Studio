using System.IO;
using System.Text.Json.Nodes;
using Editor.Canvas;
using Editor.Core.Agent;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

// 05-118: the words of a control typed on the canvas. The field they are typed in is checked in Tests.
internal static partial class Program
{
    static void CheckTexts()
    {
        var sample = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json")));
        var session = new EditorSession(sample);
        string[] roles = ["normal", "feedback", "pressed"];
        string Said(Document document, string key, string role) => new EditorSession(document).Layer(key)!.Data["states"]![role]!["text"]!.GetValue<string>();
        string All(Document document, string key) => string.Join(" ", roles.Select(role => Said(document, key, role)));
        const string button = "open-audio";

        var alike = sample.WithText(button, "normal", "A").WithText(button, "feedback", "A").WithText(button, "pressed", "A");
        Check(All(alike, button) == "A A A" && All(alike.WithText(button, "normal", "Sound"), button) == "Sound Sound Sound", "text: a button that says the same in all states gets the new words in all of them");
        Check(All(alike.WithText(button, "feedback", "On"), button) == "A On A", "text: another state than Normal gets words of its own");
        Check(All(alike.WithText(button, "feedback", "On").WithText(button, "normal", "Mic"), button) == "Mic On A", "text: where the states differ only the one named changes");
        Check(All(alike.WithText(button, "normal", " two  spaces "), button).StartsWith(" two  spaces ", StringComparison.Ordinal), "text: the words are kept as they are typed");

        string label = session.AddLayer("label", new PixelRect(700, 600, 200, 48)), shape = session.AddLayer("shape", new PixelRect(700, 500, 60, 40));
        Reject(() => session.Document.WithText(shape, "normal", "A"), "text: a shape has none");
        Check(session.HasText(label) && session.HasText(button) && !session.HasText(shape) && !session.HasText(null) && session.TextOf(label) == "Label", "text: a label and a button can be typed on the canvas");
        int steps = 0;
        while (session.Undo()) steps++;
        while (session.Redo()) { }
        string before = session.Document.Serialize();

        session.BeginText(label);
        Check(session.TextEdited == label && session.Selection == label && session.Document.Serialize() == before, "text: typing selects the layer and is no edit");
        session.EndText("Label");
        Check(session.TextEdited is null && session.Document.Serialize() == before, "text: the same words are no edit");
        session.BeginText(label);
        session.EndText(null);
        Check(session.TextEdited is null && session.Document.Serialize() == before, "text: dropped words are no edit");
        session.BeginText(label);
        session.EndText("Микрофон 1");
        Check(session.TextOf(label) == "Микрофон 1" && session.Selection == label && session.Undo() && session.Document.Serialize() == before, "text: what was typed is one step of undo");
        session.BeginText(label);
        session.EndText("");
        Check(session.Layer(label) is not null && session.TextOf(label) == "" && session.HasText(label) && session.Undo(), "text: a label left empty stays, its words may come from the control system");

        session.Select(button);
        session.ShowState("feedback");
        session.BeginText(button);
        Check(session.ShownState == "feedback", "text: the state shown is the one typed into");
        session.EndText("Playing");
        Check(Said(session.Document, button, "feedback") == "Playing" && Said(session.Document, button, "normal") == Said(sample, button, "normal") && session.Undo(), "text: only the state shown is changed");

        session.BeginText(button);
        session.Select(label);
        Check(session.TextEdited is null, "text: another selection ends the typing");
        session.BeginText(label);
        session.SetMode(EditorMode.Logic);
        Check(session.TextEdited is null && !session.HasText(label), "text: Logic ends the typing and begins none");
        session.SetMode(EditorMode.Design);
        session.EndText(null);
        session.Lock([label], true);
        bool locked = session.HasText(label);
        session.Hide([label], true);
        Check(locked && !session.HasText(label), "text: a locked layer has its words open, a hidden one does not");
        session.Undo();
        session.Undo();

        // The words being typed are not drawn under their field
        if (Draws)
        {
            SKColor[] Shot(EditorSession of)
            {
                using var bitmap = new SKBitmap(of.Size.Width, of.Size.Height);
                using (var canvas = new SKCanvas(bitmap)) CanvasRenderer.DrawScreen(canvas, of, of.Screens[0], of.Size);
                return bitmap.Pixels;
            }
            foreach (string key in new[] { label, button })
            {
                var with = Shot(session);
                var empty = new EditorSession(roles.Aggregate(session.Document, (document, role) => document.WithText(key, role, "")));
                session.BeginText(key);
                var typed = Shot(session);
                session.EndText(null);
                Check(!typed.SequenceEqual(with) && typed.SequenceEqual(Shot(empty)) && Shot(session).SequenceEqual(with), $"text: {key} is drawn without its words while they are typed, and with them after");
            }
        }

        var instance = Document.Read(ComponentInstanceFixture);
        var own = Document.Read(instance.WithText("audio-home", "normal", "Back").Serialize());
        Check(All(own, "audio-home") == "Back Back Back" &&
            All(own, "open-audio") == All(instance, "open-audio"), "text: an instance of a component gets words of its own, the other instances keep theirs");
        Check(JsonNode.Parse(own.Serialize())!["document"]!["pages"]![1]!["layers"]![0]!["overrides"]!.ToJsonString() == """{"text":"Back"}""", "text: they are one local value for all the states");

        var (applied, _) = EditorCommands.ApplyAll(alike, JsonNode.Parse("""[{"op":"setText","layer":"open-audio","text":"Sound"}]""")!.AsArray());
        Check(applied.Serialize() == alike.WithText(button, "normal", "Sound").Serialize(), "text: an agent changes the words by the same rule");
    }
}

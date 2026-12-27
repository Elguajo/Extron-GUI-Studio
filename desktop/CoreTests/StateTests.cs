using System.IO;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

// 05-079: the state the selected buttons are drawn in while they are edited. A way to look: the document, the history and
// the file never hear of it.
internal static partial class Program
{
    static void CheckShownState()
    {
        var sample = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Restaurant.json")));
        var session = new EditorSession(sample);
        var buttons = session.Screens[0].Layers.Where(layer => layer.Kind == "button").Select(layer => layer.Key).ToList();
        var (one, two, other) = (buttons[0], buttons[1], buttons[2]);
        string text = session.Document.Serialize();
        int changes = 0, shown = 0;
        session.Changed += () => changes++;
        session.StateShown += () => shown++;

        SKColor At(string key)
        {
            using var bitmap = new SKBitmap(session.Size.Width, session.Size.Height);
            using (var canvas = new SKCanvas(bitmap)) CanvasRenderer.DrawScreen(canvas, session, session.Screens[0], session.Size);
            var rect = session.RectOf(key);
            return bitmap.GetPixel((int)(rect.X + rect.Width / 2), (int)rect.Y + 5);
        }
        bool Drawn(string key, SKColor colour) => !Draws || At(key) == colour;
        SKColor Fill(string key, string role) => SKColor.Parse(session.Layer(key)!.Data["states"]![role]!["fill"]!.GetValue<string>());

        session.ShowState("feedback");
        Check(session.ShownState == "normal" && shown == 0, "shown state: with nothing selected there is nothing to show");
        Reject(() => session.ShowState("disabled"), "shown state: only the three states");

        // The sample's buttons are glass over their cards: three solid colours tell the states apart in the picture
        session.SelectMany([one, two, other]);
        foreach (var (role, colour) in new[] { ("normal", "#3355AA"), ("feedback", "#00AA55"), ("pressed", "#AA5500") }) session.EditSelection($"states.{role}.fill", colour);
        string edited = session.Document.Serialize();
        session.SelectMany([one, two]);
        (changes, shown) = (0, 0);
        session.ShowState("feedback");
        session.ShowState("feedback");
        Check(shown == 1 && changes == 0 && session.StateOf(one) == "feedback" && session.StateOf(two) == "feedback" && session.StateOf(other) == "normal",
            "shown state: every selected button, no other, and the panels are not renewed");
        if (Draws) Check(At(one) == Fill(one, "feedback") && At(two) == Fill(two, "feedback") && At(other) == Fill(other, "normal"), "shown state: the canvas draws it at once");
        session.ShowState("pressed");
        if (Draws) Check(At(one) == Fill(one, "pressed") && At(other) == Fill(other, "normal"), "shown state: another state takes its place on the canvas");
        session.ShowState("normal");
        if (Draws) Check(At(one) == Fill(one, "normal"), "shown state: Normal brings the usual look back");

        session.ShowState("feedback");
        Check(session.Document.Serialize() == edited, "shown state: the document is as it was");
        session.EditSelection("states.feedback.fill", "#112233");
        bool kept = session.ShownState == "feedback" && Drawn(two, SKColor.Parse("#112233"));
        session.Undo();
        kept &= session.ShownState == "feedback" && Drawn(two, SKColor.Parse("#00AA55"));
        session.Redo();
        Check(kept && session.ShownState == "feedback" && Drawn(two, SKColor.Parse("#112233")), "shown state: an edit, undo and redo keep it");
        session.Undo();
        session.SelectMany([two, one], one);
        Check(session.ShownState == "feedback", "shown state: the same buttons in another order keep it");

        foreach (var (what, leave) in new (string, Action)[]
        {
            ("another button", () => session.Select(other)), ("a button less", () => session.ToggleSelection(two)), ("nothing selected", () => session.Select(null)),
            ("Logic", () => session.SetMode(EditorMode.Logic)), ("another screen", () => session.ShowScreen(session.Screens[1].Key)), ("a deletion", () => { session.DeleteSelection(); session.Undo(); })
        })
        {
            session.SetMode(EditorMode.Design);
            session.SelectMany([one, two]);
            session.ShowState("feedback");
            bool was = session.ShownState == "feedback";
            leave();
            Check(was && session.ShownState == "normal", $"shown state: {what} brings Normal back");
        }

        session.SetMode(EditorMode.Logic);
        session.Select(one);
        session.ShowState("feedback");
        Check(session.ShownState == "normal", "shown state: Logic shows Normal only");
        session.SetMode(EditorMode.Design);
        session.ShowState("feedback");
        session.StartTry();
        bool usual = session.StateOf(one) == "normal" && Drawn(one, Fill(one, "normal"));
        session.StopTry();
        Check(usual && session.StateOf(one) == "normal", "shown state: Try starts and ends with Normal");
        while (session.Undo()) { }
        Check(session.Document.Serialize() == text, "shown state: undo has no steps of its own");
    }
}

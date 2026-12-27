using System.IO;
using Editor.Core.Editing;
using Editor.Core.Model;

// 05-008, step 9: Try is a run beside the editor. Whatever the finger does, the document, the undo history, the mode,
// the screen and the selection are afterwards as they were, and the next run starts from the beginning.
internal static partial class Program
{
    static void CheckTry()
    {
        var sample = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        foreach (var mode in new[] { EditorMode.Design, EditorMode.Logic })
        {
            var session = new EditorSession(sample);
            string slider = session.AddLayer("slider", new PixelRect(600, 600, 200, 40));
            string label = session.AddLayer("label", new PixelRect(600, 500, 200, 40));
            session.SelectMany([slider, label]);
            session.Nudge(5, 0);
            var later = session.Document;
            session.Undo();
            session.SelectMany([label, "open-audio"], "open-audio");
            session.SetMode(mode);
            var document = session.Document;
            string text = document.Serialize();
            string State() => $"{session.Mode} {session.ActiveScreen} {string.Join(",", session.Selected)} {session.CanUndo} {session.CanRedo}";
            string before = State();
            int changes = 0;
            session.Changed += () => changes++;
            void Down(string key) { var r = session.RectOf(key); session.TryPress(r.X + 5, r.Y + 5); }

            // Outside Try a finger does nothing
            session.TryPress(605, 605);
            session.TryMove(700, 605);
            Check(changes == 0 && session.Pressed is null && session.SliderValue(slider) == 0.5 && session.TryPage is null && session.TryPopup is null,
                $"Try from {mode}: nothing runs before it starts");

            session.StartTry();
            Check(changes == 1 && session.Trying && session.TryPage == "home" && session.TryPopup is null && session.Pressed is null && !session.CanEdit,
                $"Try from {mode}: starts on the page shown");
            // A slider is held outside its box and stops at its ends
            Down(slider);
            bool held = session.Pressed == slider;
            double first = session.SliderValue(slider);
            session.TryMove(700, 10);
            double middle = session.SliderValue(slider);
            session.TryMove(5000, 10);
            double end = session.SliderValue(slider);
            session.TryRelease();
            session.TryMove(650, 620);
            Check(held && Math.Abs(first - 0.025) < 1e-9 && Math.Abs(middle - 0.5) < 1e-9 && end == 1 && session.SliderValue(slider) == 1 && session.Pressed is null && changes == 5,
                $"Try from {mode}: a slider follows the finger until it is released");
            // A label and an empty place take the finger and do nothing
            Down(label);
            session.TryRelease();
            session.TryPress(1270, 790);
            Check(session.Pressed is null && session.TryPage == "home" && changes == 8, $"Try from {mode}: a label and an empty place do nothing");

            Down("open-audio");
            Check(session.TryPage == "audio" && session.Pressed is null, $"Try from {mode}: a page opened by Press lets the button go");
            session.TryRelease();
            Down("open-volume");
            bool shown = session.TryPopup == "volume" && session.Pressed == "open-volume";
            session.TryRelease();
            Check(shown && session.TryPage == "audio" && session.TryPopup == "volume", $"Try from {mode}: Press shows the popup over its page");

            // Nothing edits the document meanwhile
            Reject(() => session.AddLayer("button", new PixelRect(0, 0, 50, 50)), $"Try from {mode}: no new control");
            Reject(() => session.Nudge(1, 0), $"Try from {mode}: no nudge");
            Reject(() => session.CreateLink("open-audio", "volume"), $"Try from {mode}: no new link");
            session.EditLink(session.LinksFrom("open-audio")[0].Key, null);
            Check(!session.Undo() && !session.Redo() && ReferenceEquals(session.Document, document), $"Try from {mode}: no undo, no redo, the same document");

            session.StopTry();
            Check(State() == before && ReferenceEquals(session.Document, document) && document.Serialize() == text && !session.Trying &&
                session.TryPage is null && session.TryPopup is null && session.Pressed is null && session.SliderValue(slider) == 0.5,
                $"Try from {mode}: leaving it returns to {before}, the document is the same");
            session.StartTry();
            Check(session.TryPage == "home" && session.TryPopup is null && session.SliderValue(slider) == 0.5, $"Try from {mode}: the next run starts from the beginning");
            Down(slider);
            session.StartTry();
            Check(session.Pressed is null && session.SliderValue(slider) == 0.5, $"Try from {mode}: a restart forgets the held slider");
            Down(slider);
            var other = mode == EditorMode.Design ? EditorMode.Logic : EditorMode.Design;
            session.SetMode(other);
            Check(!session.Trying && session.Mode == other && session.Pressed is null && session.SliderValue(slider) == 0.5 && ReferenceEquals(session.Document, document),
                $"Try from {mode}: {other} ends it");
            session.SetMode(mode);
            Check(session.Redo() && session.Document.Serialize() == later.Serialize() && session.Undo() && session.Document.Serialize() == text && session.Undo() &&
                session.Layer(label) is null, $"Try from {mode}: the history before it goes on, redo and undo");
        }

        // An open popup covers its page: no finger reaches a slider under it
        var under = new EditorSession(sample);
        under.ShowScreen("audio");
        string covered = under.AddLayer("slider", new PixelRect(900, 700, 200, 40));
        under.StartTry();
        var opener = under.RectOf("open-volume");
        under.TryPress(opener.X + 5, opener.Y + 5);
        under.TryRelease();
        under.TryPress(1090, 720);
        Check(under.TryPopup == "volume" && under.Pressed is null && under.SliderValue(covered) == 0.5, $"Try: a popup takes the finger from the page under it ({under.SliderValue(covered)})");
        under.TryRelease();

        // What is shown decides where a run starts: a popup is not a place to start
        var popup = new EditorSession(sample);
        popup.ShowScreen("volume");
        popup.StartTry();
        Check(popup.TryPage == "home" && popup.ActiveScreen == "volume", "Try from a popup starts on the start page");
        popup.StopTry();
        Check(popup.ActiveScreen == "volume", "leaving Try shows the popup again");
        var broken = new EditorSession(sample.WithLinks([new VisualLink("lost", "open-audio", ControlEvent.Press, LinkAction.Navigate, "nowhere")]));
        Reject(broken.StartTry, "Try refuses a broken link");
        Check(!broken.Trying && broken.CanEdit, "a refused Try leaves the editor as it was");
    }
}

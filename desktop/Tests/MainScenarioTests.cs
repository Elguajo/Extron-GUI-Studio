using System.IO;
using System.Windows;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Export;
using Extron.Studio.Windows;

// 05-008: what must keep working after every architecture step, in one editor window and in the order a person works
// (docs/DEVELOPMENT_ROADMAP.ru.md, "Как не сломать работающее"). Each step is checked closely elsewhere.
internal static partial class Program
{
    static void CheckMainScenario(StudioDocument home, string dir)
    {
        string sample = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json");
        string file = Path.Combine(dir, "Scenario.studio.json");
        File.Copy(sample, file);
        var window = new EditorWindow(file) { View = new Camera(1, 0, 0) };
        var original = window.Session.Document;
        var start = window.Session.RectOf("open-audio");

        window.Press(new Point(start.X + 10, start.Y + 10), ModifierKeys.None);
        window.DragTo(new Point(start.X + 50, start.Y + 35), ModifierKeys.Alt);
        window.Release();
        var moved = start with { X = start.X + 40, Y = start.Y + 25 };
        Check(window.Session.RectOf("open-audio") == moved && window.Modified, "main scenario: a button is moved");
        window.EditKey(Key.Z, ModifierKeys.Control);
        bool undone = window.Session.Document.Serialize() == original.Serialize() && !window.Modified;
        window.EditKey(Key.Y, ModifierKeys.Control);
        Check(undone && window.Session.RectOf("open-audio") == moved, "main scenario: undo and redo");

        // A button drawn on the second screen, then an arrow from it to the first
        int audio = window.Session.Size.Width + SceneLayout.Gap;
        window.ToolKey(Key.B, down: true);
        window.Press(new Point(audio + 700, 500), ModifierKeys.None);
        window.DragTo(new Point(audio + 860, 560), ModifierKeys.None);
        window.Release();
        string back = window.Session.Selection!;
        Check(window.Session.ActiveScreen == "audio" && window.Session.RectOf(back) == new PixelRect(700, 500, 160, 60) && window.ActiveTool == "Move",
            "main scenario: a button is drawn on the second screen");
        window.Session.SetMode(EditorMode.Logic);
        window.ToolKey(Key.L, down: true);
        window.Press(new Point(audio + 710, 510), ModifierKeys.None);
        window.DragTo(new Point(640, 700), ModifierKeys.None);
        window.Release();
        Check(window.Session.Document.Behavior!.Links[^1] is { Action: StudioAction.Navigate, Target: "home" } arrow && arrow.Source == back,
            "main scenario: an arrow from it links to the first screen");
        window.SaveProject();
        string saved = window.Session.Document.Serialize();
        window.CloseTab(window.Project!);
        window.Open(file);
        var session = window.Session;
        Check(session.Document.Serialize() == saved && !window.Modified && session.RectOf("open-audio") == moved &&
            (int)session.Layer("open-audio")!.Data["objectId"]! == 101 && (int)session.Layer("open-audio")!.Data["controlId"]! == 8101 &&
            session.Document.Behavior!.Links.Count == 4 && session.Document.Behavior.Links.Take(3).SequenceEqual(original.Behavior!.Links),
            "main scenario: save and reopen keep the move, IDs and links");

        session.ShowScreen("home");
        session.SetMode(EditorMode.Logic);
        session.StartTry();
        void Tap(string key)
        {
            var rect = session.RectOf(key);
            session.TryPress(rect.X + 5, rect.Y + 5);
            session.TryRelease();
        }
        Tap("open-audio");
        bool onAudio = session.TryPage == "audio";
        Tap("open-volume");
        bool popup = session.TryPopup == "volume";
        Tap("close-volume");
        bool closed = session.TryPopup is null;
        Tap(back);
        bool home1 = session.TryPage == "home";
        session.StopTry();
        Check(onAudio && popup && closed && home1, "main scenario: Try follows old and new links, opens and closes the popup");
        Check(session.Mode == EditorMode.Logic && !session.CanUndo && session.Document.Serialize() == saved,
            "main scenario: Try returns to its mode and leaves the document alone");
        window.Close();

        string gdl = Path.Combine(dir, "Scenario-home.gdl");
        NativeHomeExport.ExportGdl(home, gdl);
        Check(new FileInfo(gdl).Length > 0, "main scenario: Home exports to GDL");
    }
}

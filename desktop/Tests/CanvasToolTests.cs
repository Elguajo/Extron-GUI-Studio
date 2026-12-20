using System.IO;
using System.Windows;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;
using SkiaSharp;

// 05-008, step 5: a control and a link are drawn by tools that need no window, and the window ends every gesture in one place.
internal static partial class Program
{
    static void CheckCanvasTools(StudioDocument home)
    {
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        var camera = new Camera(.5, 100, 80);
        int second = audio.Size.Width + SceneLayout.Gap;

        // Without a window
        var session = new EditorSession(audio);
        Check(CreateControlTool.Begin(session, camera, "button", 10, 10) is null && !session.CanUndo, "no control starts outside the screens");
        var at = camera.ToView(second + 300, 200);
        using (var tool = CreateControlTool.Begin(session, camera, "shape", at.X, at.Y)!)
        {
            Check(session.ActiveScreen == "audio" && tool.Rect == new PixelRect(300, 200, 160, 100), "a click gives the kind's usual size on the screen under it");
            var to = camera.ToView(second + 260, 140);
            Check(tool.Update(camera, to.X, to.Y, false, false) && tool.Rect == new PixelRect(260, 140, 40, 60) && !session.CanUndo,
                "a drag up and left gives the rect; the document waits for the release");
            using var image = new SKBitmap(1280, 600);
            using (var canvas = new SKCanvas(image)) tool.DrawOver(canvas, camera);
            var edge = camera.ToView(second + 260, 170);
            Check(image.GetPixel((int)edge.X, (int)edge.Y).Alpha > 0 && image.GetPixel((int)edge.X + 10, (int)edge.Y).Alpha == 0, "the frame of the new control is drawn over the canvas");
            tool.Commit();
            Check(session.RectOf(session.Selection!) == new PixelRect(260, 140, 40, 60) && session.Undo() && !session.CanUndo, "the new control is one undo step");
        }
        using (var stale = CreateControlTool.Begin(session, camera, "label", at.X, at.Y)!)
        {
            session.StartTry();
            bool dropped = !stale.IsCurrent;
            stale.Commit();
            session.StopTry();
            Check(dropped && !session.CanUndo, "Try drops a control that is being drawn");
        }
        session.SetMode(EditorMode.Logic);
        var button = camera.ToView(120, 230);
        var empty = camera.ToView(600, 600);
        Check(DrawLinkTool.Begin(session, camera, empty.X, empty.Y) is null, "an arrow starts only at a button");
        using (var miss = DrawLinkTool.Begin(session, camera, button.X, button.Y)!)
        {
            miss.Update(camera, 5, 5, false, false);
            miss.Commit();
            Check(session.Selection == "open-audio" && session.Document.Behavior!.Links.Count == 3, "an arrow released outside the screens adds nothing");
        }
        using (var link = DrawLinkTool.Begin(session, camera, button.X, button.Y)!)
        {
            var popup = camera.ToView(2 * second + 50, 50);
            link.Update(camera, popup.X, popup.Y, false, false);
            link.Commit();
            Check(session.Document.Behavior!.Links[^1] is { Source: "open-audio", Action: StudioAction.ShowPopup, Target: "volume" }, "an arrow to a popup shows it");
        }

        // In the window: each gesture is dropped by Esc, a lost mouse and Try, and leaves no undo step
        var window = new EditorWindow { View = new Camera(1, 0, 0) };
        var w = window.Session;
        var surface = (UIElement)window.FindName("Surface");
        void Lose() => surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.LostMouseCaptureEvent });
        string before = w.Document.Serialize();
        var ends = new (string Name, Action End)[]
        {
            ("Esc", () => window.EditKey(Key.Escape, ModifierKeys.None)), ("a lost mouse", Lose), ("Try", () => { w.StartTry(); w.StopTry(); })
        };
        foreach (var (name, end) in ends)
        {
            w.SetMode(EditorMode.Design);
            window.ToolKey(Key.R, down: true);
            window.Press(new Point(900, 600), ModifierKeys.None);
            window.DragTo(new Point(1000, 700), ModifierKeys.None);
            Check(window.Gesture && window.EditKey(Key.Delete, ModifierKeys.None) && w.Document.Serialize() == before, $"a control is being drawn: keys wait ({name})");
            end();
            window.Release();
            Check(!window.Gesture && !w.CanUndo && w.Document.Serialize() == before, $"{name} drops a control that is being drawn");

            w.SetMode(EditorMode.Logic);
            window.ToolKey(Key.L, down: true);
            window.Press(new Point(120, 230), ModifierKeys.None);
            window.DragTo(new Point(600, 600), ModifierKeys.None);
            bool drawing = window.Gesture;
            end();
            window.Release();
            Check(drawing && !window.Gesture && !w.CanUndo && w.Document.Serialize() == before, $"{name} drops an arrow that is being drawn");

            w.SetMode(EditorMode.Design);
            window.ToolKey(Key.V, down: true);
            window.Press(new Point(1270, 790), ModifierKeys.None);
            window.DragTo(new Point(20, 20), ModifierKeys.None);
            bool framing = window.Marqueeing;
            end();
            Check(framing && !window.Gesture && w.Selected.Count <= 1, $"{name} drops the selection frame");
        }
        // As before 05-008: a move keeps its place when the mouse is lost, and Esc takes it back
        w.SetMode(EditorMode.Design);
        var mute = w.RectOf("mute");
        window.Press(new Point(mute.X + 60, mute.Y + 30), ModifierKeys.None);
        window.DragTo(new Point(mute.X + 90, mute.Y + 50), ModifierKeys.Alt);
        Lose();
        Check(!window.Gesture && w.RectOf("mute") == mute with { X = mute.X + 30, Y = mute.Y + 20 } && w.Undo() && !w.CanUndo, "a lost mouse ends a move where it is, one undo step");
        window.Close();
    }
}

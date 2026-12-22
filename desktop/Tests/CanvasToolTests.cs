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
        foreach (string kind in new[] { "button", "label", "shape", "slider" })
        {
            using ICanvasTool creation = CreateControlTool.Begin(session, camera, kind, at.X, at.Y)!;
            Check(creation.ReturnToMoveOnFinish, $"{kind}: the creation gesture requests returning to Move on explicit finish");
        }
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
            Check(!((ICanvasTool)link).ReturnToMoveOnFinish, "Link keeps its tool selected on explicit finish");
            var popup = camera.ToView(2 * second + 50, 50);
            link.Update(camera, popup.X, popup.Y, false, false);
            link.Commit();
            Check(session.Document.Behavior!.Links[^1] is { Source: "open-audio", Action: StudioAction.ShowPopup, Target: "volume" }, "an arrow to a popup shows it");
        }

        CheckLinkEnds(audio);
        CheckCreateToolFinish();
        CheckToolPreviews(home);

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
            string expectedTool = name == "Esc" ? "Move" : "shape";
            string expectedButton = name == "Esc" ? "MoveTool" : "ShapeTool";
            Check(window.ActiveTool == expectedTool && ((System.Windows.Controls.RadioButton)window.FindName(expectedButton)).IsChecked == true,
                $"{name} leaves the creation tool selection as expected");

            w.SetMode(EditorMode.Logic);
            window.ToolKey(Key.L, down: true);
            window.Press(new Point(120, 230), ModifierKeys.None);
            window.DragTo(new Point(600, 600), ModifierKeys.None);
            bool drawing = window.Gesture;
            end();
            window.Release();
            Check(drawing && !window.Gesture && !w.CanUndo && w.Document.Serialize() == before, $"{name} drops an arrow that is being drawn");
            Check(window.ActiveTool == "Link" && window.ToolKey(Key.Escape, down: true) && window.ActiveTool == "Move", $"{name} keeps Link for the next arrow, Esc then leaves it");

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
        CheckEscapeWhileHeld();
    }

    // 05-025: the tool brings what it shows, the renderer and the window know no tool by its type
    private sealed class ProbeTool : ICanvasTool
    {
        public bool IsCurrent => true;
        public bool HidesFrames { get; init; }
        public bool Update(Camera camera, double x, double y, bool shift, bool alt) => false;
        public void Commit() { }
        public void Dispose() { }
        public void DrawOver(SKCanvas canvas, Camera camera)
        {
            using var paint = new SKPaint { Color = SKColors.Lime };
            canvas.DrawRect(2, 2, 10, 10, paint);
        }
    }

    static void CheckToolPreviews(StudioDocument home)
    {
        const int width = 1300, height = 820;
        static SKColor[] Pixels(Action<SKCanvas> paint)
        {
            using var image = new SKBitmap(width, height);
            using (var canvas = new SKCanvas(image)) paint(canvas);
            return image.Pixels;
        }
        var view = new Camera(1, 10.5, 10.5);  // a 1 px line fills whole pixels, so its colour is exact
        var session = new EditorSession(home);
        SKColor[] Drawn(ICanvasTool? tool) => Pixels(canvas => CanvasRenderer.Draw(canvas, session, view, tool, null, false, null));
        session.Select(null);
        var bare = Drawn(null);
        session.Select("title");
        var selected = Drawn(null);
        static bool Inside(int i) => i % width is >= 2 and < 12 && i / width is >= 2 and < 12;
        bool Over(SKColor[] shown, SKColor[] under) => Enumerable.Range(0, shown.Length).All(i => shown[i] == (Inside(i) ? SKColors.Lime : under[i]));
        Check(!bare.SequenceEqual(selected) && Over(Drawn(new ProbeTool()), selected) && Over(Drawn(new ProbeTool { HidesFrames = true }), bare),
            "the canvas shows a tool it has never seen, over the frames or in place of them");

        // The selection frame through the window's own Paint
        var window = new EditorWindow { View = view };
        var w = window.Session;
        SKColor[] Shown() => Pixels(window.Paint);
        SKColor At(SKColor[] image, double x, double y) { var p = view.ToView(x, y); return image[(int)p.Y * width + (int)p.X]; }
        static bool Accent(SKColor c) => Math.Abs(c.Red - 0x4C) < 40 && Math.Abs(c.Green - 0x8D) < 40 && c.Blue > 215;
        w.Select("title");
        var title = w.RectOf("title");
        var mute = w.RectOf("mute");
        var volume = w.RectOf("volume");
        var idle = Shown();
        var from = new Point(5.5, view.ToView(0, mute.Y - 6).Y);
        window.Press(from, ModifierKeys.None);
        window.DragTo(from + new Vector(2, 2), ModifierKeys.None);
        Check(window.Marqueeing && Shown().SequenceEqual(idle), "a press below the threshold draws no frame");
        var corner = view.ToView(Math.Max(mute.Right, volume.Right) + 6, Math.Max(mute.Bottom, volume.Bottom) + 6);
        window.DragTo(new Point(corner.X, corner.Y), ModifierKeys.None);
        var framing = Shown();
        Check(Accent(At(framing, mute.X, mute.Y + mute.Height / 2)) && Accent(At(framing, volume.X, volume.Y + volume.Height / 2)) &&
            Accent(At(framing, from.X - view.X, mute.Y + 20)) && w.Selected.SequenceEqual(["title"]),
            "the frame and the layers it covers are outlined before the release");
        Check(Accent(At(idle, title.X, title.Y + title.Height / 2)) && !Accent(At(framing, title.X, title.Y + title.Height / 2)),
            "the old selection loses its frame while the new one is being drawn");
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(Shown().SequenceEqual(idle), "Esc brings the canvas back as it was");
        window.Press(from, ModifierKeys.None);
        window.DragTo(new Point(corner.X, corner.Y), ModifierKeys.None);
        window.Release();
        var released = Shown();
        w.Select("title");
        w.SelectMany(["mute", "volume"]);
        Check(w.SelectionBounds is not null && Shown().SequenceEqual(released), "after the release only the selection's own frames stay");
        window.Close();
    }

    static void CheckCreateToolFinish()
    {
        var window = new EditorWindow { View = new Camera(1, 0, 0) };
        var session = window.Session;
        string before = session.Document.Serialize();
        var at = new Point(880, 580);
        bool MoveChosen() => window.ActiveTool == "Move" &&
            ((System.Windows.Controls.RadioButton)window.FindName("MoveTool")).IsChecked == true;
        foreach (var (key, kind) in new[] { (Key.B, "button"), (Key.T, "label"), (Key.R, "shape"), (Key.S, "slider") })
        {
            window.ToolKey(key, down: true);
            window.Press(new Point(-50, -50), ModifierKeys.None);
            window.Release();
            Check(window.ActiveTool == kind && !window.Gesture && !session.CanUndo, $"{kind}: a miss keeps the creation tool");

            window.Press(at, ModifierKeys.None);
            Check(window.Gesture && window.ActiveTool == kind && session.Document.Serialize() == before,
                $"{kind}: the tool stays selected during creation");
            window.Release();
            Check(!window.Gesture && MoveChosen() && session.Layer(session.Selection)?.Kind == kind && session.Undo() && !session.CanUndo &&
                session.Document.Serialize() == before, $"{kind}: a click creates once, returns to Move and has one undo step");

            window.ToolKey(key, down: true);
            window.Press(at, ModifierKeys.None);
            window.DragTo(at + new Vector(100, 70), ModifierKeys.None);
            window.Release();
            Check(!window.Gesture && MoveChosen() && session.RectOf(session.Selection!) == new PixelRect(880, 580, 100, 70) &&
                session.Undo() && !session.CanUndo && session.Document.Serialize() == before, $"{kind}: drawing returns to Move and has one undo step");
        }
        window.ToolKey(Key.R, down: true);
        Check(window.ToolKey(Key.Escape, down: true) && MoveChosen() && !session.CanUndo, "Esc without a gesture also leaves the creation tool");
        window.Close();
    }

    // 05-017: links as FigJam's connectors. The Link tool stays on; an arrow's end is pulled to another screen
    static void CheckLinkEnds(StudioDocument audio)
    {
        var view = new Camera(.25, 40, 120);
        int step = audio.Size.Width + SceneLayout.Gap;
        // Where the mouse finds the arrow's end
        static Point End(EditorSession session, Camera camera, string link)
        {
            for (int y = 0; y < 600; y += 3)
                for (int x = 0; x < 1300; x += 3)
                    if (LinkCurves.EndAt(session, camera, x, y) == link) return new(x + 3, y + 3);
            throw new Exception($"No end of '{link}' on the canvas");
        }
        Point On(int screen, double x, double y) { var p = view.ToView(screen * step + x, y); return new(p.X, p.Y); }

        var session = new EditorSession(audio);
        Check(LinkCurves.EndAt(session, view, 0, 0) is null && RetargetLinkTool.Begin(session, view, 300, 200) is null, "Design has no arrow ends");
        session.SetMode(EditorMode.Logic);
        var at = End(session, view, "to-audio");
        var popup = On(2, 640, 700);
        SKColor[] Shot(EditorSession session, ICanvasTool? tool = null)
        {
            using var image = new SKBitmap(1300, 600);
            using var canvas = new SKCanvas(image);
            CanvasRenderer.Draw(canvas, session, view, tool, null, false, null);
            return image.Pixels;
        }
        using (var pull = RetargetLinkTool.Begin(session, view, at.X, at.Y)!)
        {
            pull.Commit();
            Check(session.Selection == "open-audio" && !session.CanUndo, "a click on an arrow's end selects its button and changes nothing");
            pull.Update(view, 10, 10, false, false);
            pull.Commit();
            Check(!session.CanUndo, "an end let go outside the screens goes back");
            pull.Update(view, popup.X, popup.Y, false, false);
            Check(!session.CanUndo, "the document waits for the release");
            pull.Commit();
            Check(session.Document.Behavior!.Links.Single(l => l.Key == "to-audio") is { Target: "volume", Action: StudioAction.ShowPopup }, "an end let go on a popup leads the link there and shows it");
            Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == audio.Serialize(), "one undo brings the target back");
        }

        // One link alone, so that nothing else crosses its end. Compared round that end: elsewhere the pulled arrow is
        // drawn over the button's frame and a finished one under it
        var one = new EditorSession(audio.WithLinks(audio.Behavior!.Links.Where(l => l.Key == "to-audio")));
        one.SetMode(EditorMode.Logic);
        var grab = End(one, view, "to-audio");
        using (var pull = RetargetLinkTool.Begin(one, view, grab.X, grab.Y)!)
        {
            var first = Shot(one);
            pull.Update(view, popup.X, popup.Y, false, false);
            var held = Shot(one, pull);
            pull.Commit();
            var landed = Shot(one);
            var tip = End(one, view, "to-audio");
            var round = Enumerable.Range(0, landed.Length).Where(i => Math.Abs(i % 1300 - tip.X) < 14 && Math.Abs(i / 1300 - tip.Y) < 14).ToList();
            Check(round.All(i => held[i] == landed[i]) && round.Any(i => landed[i] != first[i]), "over a screen the pulled arrow already lies as it will after the release");
        }

        var window = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")) { View = view };
        var w = window.Session;
        w.SetMode(EditorMode.Logic);
        string before = w.Document.Serialize();
        int count = w.Document.Behavior!.Links.Count;
        window.ToolKey(Key.L, down: true);
        var button = On(0, 120, 230);
        window.Press(button, ModifierKeys.None);
        window.Release();
        Check(!w.CanUndo && window.ActiveTool == "Link", "a click on a button with Link draws no link to its own page");
        foreach (var to in new[] { popup, On(0, 1200, 760) })
        {
            window.Press(button, ModifierKeys.None);
            window.DragTo(to, ModifierKeys.None);
            window.Release();
        }
        Check(w.Document.Behavior!.Links.Count == count + 2 && window.ActiveTool == "Link", "two links in a row without choosing Link again");
        Check(window.ToolKey(Key.V, down: true) && window.ActiveTool == "Move" && w.Undo() && w.Undo() && !w.CanUndo && w.Document.Serialize() == before, "each of them is its own undo step, V leaves Link");

        at = End(w, view, "to-audio");
        window.Press(at, ModifierKeys.None);
        window.DragTo(popup, ModifierKeys.None);
        Check(window.Gesture && window.EditKey(Key.Escape, ModifierKeys.None) && !window.Gesture && w.Document.Serialize() == before && window.ActiveTool == "Move", "Esc puts a pulled end back");
        window.Press(at, ModifierKeys.None);
        window.DragTo(popup, ModifierKeys.None);
        window.Release();
        Check(w.Document.Behavior!.Links.Single(l => l.Key == "to-audio").Target == "volume" && w.Undo() && !w.CanUndo && w.Document.Serialize() == before, "in the window: pulled to a popup, one undo step");
        w.SetMode(EditorMode.Design);
        window.Press(at, ModifierKeys.None);
        window.DragTo(popup, ModifierKeys.None);
        window.Release();
        Check(w.Document.Serialize() == before, "Design leaves links alone");
        window.Close();
    }

    // Esc with the button still down, through the shown window's own key and mouse handlers and a real mouse capture
    static void CheckEscapeWhileHeld()
    {
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.View = new Camera(0.5, 0, 0);
        var session = window.Session;
        session.SetMode(EditorMode.Design);
        var surface = (UIElement)window.FindName("Surface");
        var source = PresentationSource.FromVisual(window)!;
        void Escape() => surface.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        void Move() => surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseMoveEvent });
        void Up() => surface.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.MouseUpEvent });
        var start = session.RectOf("mute");
        string before = session.Document.Serialize();
        var at = new Point((start.X + 60) / 2.0, (start.Y + 30) / 2.0);
        var to = new Point(at.X + 50, at.Y + 40);

        window.Press(at, ModifierKeys.None);
        window.DragTo(to, ModifierKeys.Alt);
        Check(window.Dragging && surface.IsMouseCaptured, "a held drag captures the mouse");
        Escape();
        Check(!window.Gesture && !surface.IsMouseCaptured && session.RectOf("mute") == start && session.Selection == "mute",
            "Esc while the button is held puts the layer back, frees the mouse and keeps the selection");
        Move();
        Up();
        Check(!window.Gesture && !session.CanUndo && session.Document.Serialize() == before, "moving on and letting go after Esc adds no undo step");

        window.Press(at, ModifierKeys.None);
        window.DragTo(to, ModifierKeys.Alt);
        window.Release();
        Check(!surface.IsMouseCaptured && session.RectOf("mute") == start with { X = start.X + 100, Y = start.Y + 80 } &&
            session.Undo() && !session.CanUndo && session.RectOf("mute") == start, "the next drag works and is one undo step");
        window.Close();
    }
}

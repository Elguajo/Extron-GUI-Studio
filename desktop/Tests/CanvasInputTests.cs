using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

// 05-026: which tool takes a press, and what is under the mouse, decided without a window
internal static partial class Program
{
    static void CheckCanvasInput(Document home)
    {
        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json")));
        var camera = new Camera(.5, 40, 60);
        var session = new EditorSession(audio);
        PressResult Press(string chosen, double x, double y, bool twice = false)
        {
            var at = camera.ToView(x, y);
            var result = CanvasInput.Press(session, camera, chosen, at.X, at.Y, twice, shift: false);
            result.Tool?.Dispose();
            return result;
        }
        HoverResult Hover(double x, double y) { var at = camera.ToView(x, y); return CanvasInput.Hover(session, camera, at.X, at.Y); }

        var button = session.RectOf("open-audio");
        double midX = button.X + button.Width / 2, midY = button.Y + button.Height / 2;
        foreach (string kind in new[] { "button", "label", "shape", "slider" })
            Check(Press(kind, midX, midY).Tool is CreateControlTool, $"{kind} chosen: a press on a layer draws a new control and does not take the layer");
        Check(session.Selection is null && Press("shape", -100, -80) == default, "a creation tool outside the screens takes nothing");
        Check(Press(ToolChoice.Move, midX, midY).Tool is MoveResizeTool { Preview: null } && session.Selection == "open-audio", "Move: a press on a layer selects it and holds it");
        Check(Press(ToolChoice.Move, button.Right, midY).Tool is MoveResizeTool && Hover(button.Right, midY) is { Grip: Grip.Right, Link: null } &&
            Hover(midX, midY) == new HoverResult("open-audio", null, Grip.None), "the selected layer's side is a grip, its middle is the layer");
        Check(Press(ToolChoice.Move, 900, 700) is { Tool: MarqueeTool, Pan: false } && Hover(900, 700) == default, "Move: empty page space begins the selection frame");
        Check(Press(ToolChoice.Move, 900, 700, twice: true) == new PressResult(FocusScreen: true), "a double click there asks the window to show the page");

        session.SetMode(EditorMode.Logic);
        Check(Press("shape", midX, midY).Tool is null && session.Document.Serialize() == audio.Serialize(), "Logic draws no controls, whatever is chosen");
        Check(Press(ToolChoice.Link, midX, midY).Tool is DrawLinkTool && Press(ToolChoice.Link, 900, 700) == default, "Link begins at a button and nowhere else");
        Check(Press(ToolChoice.Move, session.Size.Width + SceneLayout.Gap / 2, 700) == new PressResult(Pan: true), "Move in Logic: the field between screens moves the view");
        (double X, double Y)? end = null;
        for (double y = 0; y < 460 && end is null; y += 2)
            for (double x = 0; x < 900 && end is null; x += 2)
                if (LinkCurves.EndAt(session, camera, x, y) is not null) end = (x + 2, y + 2);
        var pull = CanvasInput.Press(session, camera, ToolChoice.Move, end!.Value.X, end.Value.Y, false, false);
        Check(pull.Tool is RetargetLinkTool { PulledLink: { } pulled } && CanvasInput.Hover(session, camera, end.Value.X, end.Value.Y) is { Layer: null } over &&
            over.Link == pulled, "the arrow's end under the mouse is the one a press takes");
        session.StartTry();
        Check(Press(ToolChoice.Move, midX, midY) == default && !session.CanUndo, "Try leaves the press to the panel");

        // Shift goes down and up while the mouse stands still
        var window = new EditorWindow { View = new Camera(1, 0, 0) };
        var w = window.Session;
        var mute = w.RectOf("mute");
        var from = new Point(mute.X + mute.Width / 2, mute.Y + mute.Height / 2);
        string untouched = w.Document.Serialize();
        string Position() { var f = (FieldPair)window.InspectorPanel.Sections[0].Rows[0]; return $"{f.LeftValue}, {f.RightValue}"; }
        window.Press(from, ModifierKeys.None);
        window.DragTo(from + new Vector(200, 20), ModifierKeys.Alt);
        string free = Position();
        window.ChangeModifiers(ModifierKeys.Shift | ModifierKeys.Alt);
        string locked = Position();
        window.ChangeModifiers(ModifierKeys.Alt);
        Check(free == $"{mute.X + 200}, {mute.Y + 20}" && locked == $"{mute.X + 200}, {mute.Y}" && Position() == free && !w.CanUndo,
            "a modifier alone changes a held drag and its numbers");
        window.EditKey(Key.Escape, ModifierKeys.None);
        window.ChangeModifiers(ModifierKeys.Shift);
        Check(!window.Gesture && !w.CanUndo && w.Document.Serialize() == untouched, "without a gesture a modifier does nothing");
        window.Close();

        // The window's own mouse handler. A test cannot place the mouse, so the view brings each spot under it
        window = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"));
        w = window.Session;
        var surface = (FrameworkElement)window.FindName("Surface");
        var mouse = Mouse.GetPosition(surface);
        Cursor? Over(double viewX, double viewY)
        {
            window.View = new Camera(.5, 40 + mouse.X - viewX, 60 + mouse.Y - viewY);
            surface.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseMoveEvent });
            return surface.Cursor;
        }
        var side = camera.ToView(button.Right, midY);
        Check(Over(side.X, side.Y) is null, "no resize cursor over a layer that is not selected");
        w.Select("open-audio");
        Check(Over(side.X, side.Y) == Cursors.SizeWE && Over(end.Value.X, end.Value.Y) is null, "the mouse over the selected layer's side shows the resize cursor; Design has no arrow ends");
        w.SetMode(EditorMode.Logic);
        Check(Over(end.Value.X, end.Value.Y) == Cursors.Hand && Over(side.X, side.Y) is null, "in Logic the arrow's end shows the hand and a layer's side nothing");
        window.ToolKey(Key.L, down: true);
        Check(Over(end.Value.X, end.Value.Y) == Cursors.Cross, "a chosen tool keeps its own cursor over an arrow's end");
        window.Close();

        CheckPanFrames();
        CheckZoomGlide();
        CheckZoomFrames();
    }

    static void CheckPanFrames()
    {
        var window = new EditorWindow();
        window.Show();
        var surface = (SkiaSurface)window.FindName("Surface");
        // Keep physical mouse movement out of the scripted drag while the dispatcher runs.
        surface.PreviewMouseMove += (_, e) => e.Handled = true;
        window.ToolKey(Key.H, down: true);
        void Pan()
        {
            window.View = new Camera(.5, 40, 60);
            window.Press(new Point(300, 300), ModifierKeys.None);
            window.DragTo(new Point(320, 290), ModifierKeys.None);
        }
        // A window that takes the mouse ends the pan where the pointer was
        Pan();
        surface.ReleaseMouseCapture();
        window.DragTo(new Point(295, 305), ModifierKeys.None);
        window.Release();
        var lost = window.View;
        DispatcherFrame loop = null!;
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        timeout.Tick += (_, _) => loop.Continue = false;
        bool intermediate = false;
        void Observe(object? sender, EventArgs args)
        {
            intermediate |= window.View.X is > 40 and < 60;
            if (window.View.X == 60) loop.Continue = false;
        }
        // While the frames run another program's window may take the mouse too (05-130): then the pan is made again
        for (int i = 0; i < 5 && (i == 0 || !surface.IsMouseCaptured); i++)
        {
            intermediate = false;
            loop = new DispatcherFrame();
            Pan();
            CompositionTarget.Rendering += Observe;
            timeout.Start();
            Dispatcher.PushFrame(loop);
            timeout.Stop();
            CompositionTarget.Rendering -= Observe;
        }
        var settled = window.View;
        window.DragTo(new Point(295, 305), ModifierKeys.None);
        window.Release();
        var released = window.View;
        Point Middle(RoutedEvent action)
        {
            var e = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Middle) { RoutedEvent = action };
            var position = e.GetPosition(surface);
            surface.RaiseEvent(e);
            return position;
        }
        window.ToolKey(Key.V, down: true);
        var start = Middle(Mouse.MouseDownEvent);
        bool captured = surface.IsMouseCaptured;
        window.DragTo(start + new Vector(20, 10), ModifierKeys.None);
        var delta = Middle(Mouse.MouseUpEvent) - start;
        bool stopped = captured && !surface.IsMouseCaptured && Math.Abs(window.View.X - released.X - delta.X) < .001 &&
            Math.Abs(window.View.Y - released.Y - delta.Y) < .001;
        window.Close();
        Check(lost == new Camera(.5, 60, 50), "Pan ends at the pointer when another window takes the mouse");
        Check(intermediate && settled == new Camera(.5, 60, 50), "Pan eases into the pointer position across frames");
        Check(released == new Camera(.5, 35, 65), "Pan reverses and stops exactly on release");
        Check(stopped, "Middle pan uses the release position even without a final move");
    }

    // The way of one zoom to the next, by the time alone (05-119)
    static void CheckZoomGlide()
    {
        var start = new Camera(.5, 40, 60);
        const double x = 300, y = 200, turn = 1.16;
        var (worldX, worldY) = start.ToWorld(x, y);
        List<Camera> Way(ZoomGlide glide, Camera camera, double frame)
        {
            var way = new List<Camera>();
            while (glide.Moving && way.Count < 1000) way.Add(camera = glide.Step(camera, frame));
            return way;
        }
        ZoomGlide To(double scale) { var glide = new ZoomGlide(); glide.Aim(scale, x, y); return glide; }

        var zoomIn = Way(To(.5 * turn), start, 1000 / 60.0);
        var steps = zoomIn.Prepend(start).Zip(zoomIn, (a, b) => Math.Log(b.Scale / a.Scale)).ToList();
        Check(zoomIn[^1].Scale == .5 * turn && steps.All(step => step >= 0) && steps.Max() < Math.Log(turn) * .4 && steps[0] < steps.Max(),
            "zoom: a turn of the wheel sets off softly, never goes back or past its goal, and ends exactly on it");
        Check(zoomIn.Count * 1000 / 60.0 < 350 && zoomIn[6].Scale > .5 * Math.Pow(turn, .85), "zoom: a turn is nearly done in 120 ms and still within 350");
        Check(zoomIn.All(at => at.ToWorld(x, y) is var (wx, wy) && Math.Abs(wx - worldX) < 1e-6 && Math.Abs(wy - worldY) < 1e-6),
            "zoom: the point under the mouse stays under it in every frame");

        Camera After(double frame, int frames) { var glide = To(1); var at = start; for (int i = 0; i < frames; i++) at = glide.Step(at, frame); return at; }
        Check(Math.Abs(After(5, 20).Scale - After(50, 2).Scale) < 1e-9, "zoom: the way does not depend on the frame rate");

        // The second turn comes while the first is on its way
        var two = To(.5 * turn);
        var camera = start;
        double before = 0;
        for (int i = 0; i < 3; i++) { double was = camera.Scale; camera = two.Step(camera, 16); before = Math.Log(camera.Scale / was); }
        two.Aim(two.Goal(camera) * turn, x, y);
        double next = Math.Log(two.Step(camera, 16).Scale / camera.Scale);
        Check(next >= before, "zoom: the next turn takes the speed over, without a stop between them");
        Check(Math.Abs(two.Goal(camera) - .5 * turn * turn) < 1e-9, "zoom: turns add up from the goal, not from the frame they came at");
        Check(Way(To(100), start, 16)[^1].Scale == ZoomGlide.Most && Way(To(.0001), start, 16)[^1].Scale == ZoomGlide.Least, "zoom: it stops at both ends of the scale");
    }

    // The same in the window
    static void CheckZoomFrames()
    {
        var window = new EditorWindow();
        window.Show();
        var surface = (SkiaSurface)window.FindName("Surface");
        surface.PreviewMouseMove += (_, e) => e.Handled = true;
        var mouse = new Point(300, 200);
        // Frames until the zoom stands, or as many as asked for
        List<Camera> Frames(int most = int.MaxValue)
        {
            var seen = new List<Camera> { window.View };
            var loop = new DispatcherFrame();
            var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            timeout.Tick += (_, _) => loop.Continue = false;
            int still = 0;  // WPF may ask twice for one frame, so only a zoom that is over counts
            void Observe(object? sender, EventArgs args)
            {
                still = window.View == seen[^1] ? still + 1 : 0;
                if (still == 0) seen.Add(window.View);
                if (still > 5 && !window.Zooming || seen.Count > most) loop.Continue = false;
            }
            CompositionTarget.Rendering += Observe;
            timeout.Start();
            Dispatcher.PushFrame(loop);
            timeout.Stop();
            CompositionTarget.Rendering -= Observe;
            return seen;
        }
        bool Near(double a, double b) => Math.Abs(a - b) < 1e-6;
        bool animated = SystemParameters.ClientAreaAnimation;

        window.View = new Camera(.5, 40, 60);
        var (worldX, worldY) = window.View.ToWorld(mouse.X, mouse.Y);
        window.Wheel(120, mouse);
        window.Wheel(120, mouse);
        var way = Frames();
        Check(Near(way[^1].Scale, .5 * Math.Exp(.3)) && (!animated || way.Count > 4) && way.All(at => at.ToWorld(mouse.X, mouse.Y) is var (x, y) && Near(x, worldX) && Near(y, worldY)),
            $"zoom: two turns of the wheel go over several frames about the mouse ({way.Count} views, {way[^1].Scale:F4}, still zooming {window.Zooming})");
        Check((string)((System.Windows.Controls.Button)window.FindName("ZoomValue")).Content == "67%", "zoom: the status line shows where it came to");

        window.View = new Camera(.5, 40, 60);
        surface.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, -120) { RoutedEvent = Mouse.MouseWheelEvent });
        bool began = window.Zooming == animated;
        var back = Frames();
        Check(began && Near(back[^1].Scale, .5 * Math.Exp(-.15)), $"zoom: the canvas takes the wheel itself, and back is out (began {began}, {back.Count} views, {back[^1].Scale:F4}, still zooming {window.Zooming})");

        window.View = new Camera(.5, 40, 60);
        window.Wheel(30, mouse);
        Check(Near(window.View.Scale, .5 * Math.Exp(.0375)), "zoom: a part of a turn, as a touchpad sends, is taken at once");

        window.View = new Camera(.5, 40, 60);
        window.Wheel(120, mouse);
        Frames(2);
        window.View = new Camera(1, 5, 5);
        Check(Frames().Count == 1 && window.View == new Camera(1, 5, 5), "zoom: a view set by something else is not carried further");

        // The field dragged while it still zooms: both arrive, the world's point stays under the mouse
        window.View = new Camera(.5, 40, 60);
        window.ToolKey(Key.H, down: true);
        window.Wheel(120, mouse);
        window.Press(mouse, ModifierKeys.None);
        window.DragTo(mouse + new Vector(80, 30), ModifierKeys.None);
        Frames();
        window.Release();
        var (heldX, heldY) = window.View.ToWorld(mouse.X + 80, mouse.Y + 30);
        Check(Near(window.View.Scale, .5 * Math.Exp(.15)) && Math.Abs(heldX - worldX) < .001 && Math.Abs(heldY - worldY) < .001, "zoom: the field dragged during a zoom stays under the hand");
        window.Close();
    }
}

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

        CheckCopyCursor();
        CheckPanFrames();
        CheckZoomGlide();
        CheckZoomFrames();
        CheckWheelTurn();
        CheckTouchpad();
    }

    // 05-139: Alt over a layer shows a second arrow, wherever a drag would pull out a copy
    static void CheckCopyCursor()
    {
        var window = new EditorWindow { View = new Camera(1, 0, 0) };
        var w = window.Session;
        var surface = (FrameworkElement)window.FindName("Surface");
        var copy = CopyCursor.Shown;
        var mute = w.RectOf("mute");
        Point middle = new(mute.X + mute.Width / 2, mute.Y + mute.Height / 2), side = new(mute.Right, middle.Y), empty = new(-30, -30);
        string document = w.Document.Serialize();
        Cursor? Alt(Point at, bool down = true)
        {
            window.PointAt(at);
            window.ShowAlt(down ? ModifierKeys.Alt : ModifierKeys.None);
            return surface.Cursor;
        }
        Check(copy != Cursors.Arrow && copy == CopyCursor.Shown, "copy cursor: made of the arrow of Windows, once");
        Check(Alt(middle) == copy && Alt(middle, down: false) is null, "copy cursor: Alt over a layer shows it with the mouse standing still, let go it is the arrow again");
        Check(Alt(empty) is null, "copy cursor: nothing to copy beside the layers");
        w.Select("mute");
        Check(Alt(middle) == copy && Alt(side) == Cursors.SizeWE, "copy cursor: over a selected layer too, its side still resizes");
        w.SelectMany(["mute", "volume"]);
        Check(Alt(middle) == copy && Alt(middle, down: false) == Cursors.Hand, "copy cursor: over the ring of an even row, which without Alt changes the order");
        w.Select("mute");

        Alt(middle, down: false);
        window.Press(middle, ModifierKeys.Alt);
        window.DragTo(middle + new Vector(40, 0), ModifierKeys.Alt);
        bool held = surface.Cursor == copy;
        window.DragTo(middle + new Vector(60, 0), ModifierKeys.None);
        window.ShowAlt(ModifierKeys.None);
        Check(held && surface.Cursor == copy, "copy cursor: it stays while the copy is dragged, Alt let go or not");
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(surface.Cursor is null && w.Document.Serialize() == document, "copy cursor: gone with the gesture when Alt is up");
        window.Press(middle, ModifierKeys.None);
        window.DragTo(middle + new Vector(40, 0), ModifierKeys.Alt);
        window.ShowAlt(ModifierKeys.Alt);
        Check(surface.Cursor is null, "copy cursor: Alt pressed on the way only stops snapping and shows no copy");
        window.EditKey(Key.Escape, ModifierKeys.None);

        window.ToolKey(Key.B, down: true);
        Check(Alt(middle) == Cursors.Cross, "copy cursor: a chosen tool keeps its own");
        window.ToolKey(Key.V, down: true);
        w.SetMode(EditorMode.Logic);
        Check(Alt(middle) != copy, "copy cursor: Logic copies nothing");
        window.Close();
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
        Check(Near(window.View.Scale, .5 * Math.Exp(.0375)), "zoom: a part of a turn, as Ctrl with two fingers sends, is taken at once");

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

    // Whose the turn of a wheel is, by its size and time alone (05-135)
    static void CheckWheelTurn()
    {
        var turns = new WheelTurn();
        Check(new[] { 1000, 1030, 1060, 2000 }.All(time => !turns.Fingers(-120, time)) && !turns.Fingers(240, 2020), "touchpad: whole notches are a mouse's wheel");
        // As it was measured: the speed of a stroke passes a whole notch on its way
        Check(new[] { 3, 7, 13, 120, 240, 103, 26, 3 }.Select((delta, i) => turns.Fingers(delta, 5000 + i * 8)).All(one => one) && !turns.Mistook, "touchpad: small parts are fingers, a whole notch among them too");
        Check(!turns.Fingers(120, 5400), "touchpad: a notch some time after the stroke is the wheel again");
        Check(!turns.Fingers(120, 9000) && turns.Fingers(103, 9008) && turns.Mistook && turns.Fingers(99, 9016) && !turns.Mistook, "touchpad: a stroke that begins with a whole notch is seen by its second part, once");
        Check(!turns.Fingers(120, 12000) && turns.Fingers(3, 12200) && !turns.Mistook, "touchpad: a notch long before a stroke stays the wheel's");
        Check(turns.Fingers(120, 15000, sideways: true), "touchpad: sideways is never a zoom");
        Check(!turns.Fingers(120, int.MaxValue) && turns.Fingers(3, int.MinValue + 5) && turns.Mistook && turns.Fingers(120, int.MinValue + 13), "touchpad: the clock of Windows may run over");
        turns.Forget();
        Check(!turns.Fingers(120, int.MinValue + 20), "touchpad: after a pinch it is told anew");
    }

    static void CheckTouchpad()
    {
        var window = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json"));
        window.Show();
        var surface = (SkiaSurface)window.FindName("Surface");
        surface.PreviewMouseMove += (_, e) => e.Handled = true;
        var mouse = new Point(300, 200);
        int time = 1000;
        var start = new Camera(.5, 40, 60);
        bool Near(Camera at, double scale, double x, double y) => Math.Abs(at.Scale - scale) < 1e-9 && Math.Abs(at.X - x) < 1e-6 && Math.Abs(at.Y - y) < 1e-6;
        void Stroke(params int[] parts) { time += 1000; foreach (int part in parts) window.Turn(part, ModifierKeys.None, time += 8, mouse); }

        window.View = start;
        Stroke(6, 30, 120, 84);
        Check(Near(window.View, .5, 40, 260) && !window.Zooming, $"touchpad: two fingers move the field down at once, the zoom stays ({window.View})");
        Stroke(-12, -12);
        Check(Near(window.View, .5, 40, 240), "touchpad: and back up");
        time += 1000;
        window.Sideways(36, time += 8, mouse);
        window.Turn(-12, ModifierKeys.None, time += 2, mouse);
        window.Sideways(24, time += 6, mouse);
        Check(Near(window.View, .5, -10, 230), $"touchpad: to the right the view goes right, aslant both ways count ({window.View})");

        window.View = start;
        Stroke(120, 84);
        Check(Near(window.View, .5, 40, 230) && !window.Zooming, $"touchpad: a stroke that begins with a whole notch does not zoom, and nothing of it is lost ({window.View})");

        surface.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, time + 1000, 18) { RoutedEvent = Mouse.MouseWheelEvent });
        Check(Near(window.View, .5, 40, 245), "touchpad: the canvas takes the stroke itself");

        window.View = start;
        window.Turn(120, ModifierKeys.Control, time += 2000, mouse);
        window.Turn(120, ModifierKeys.Control, time += 25, mouse);
        var loop = new DispatcherFrame();
        var timeout = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        void Stand(object? sender, EventArgs e) => loop.Continue = window.Zooming;
        timeout.Tick += (_, _) => loop.Continue = false;
        CompositionTarget.Rendering += Stand;
        timeout.Start();
        Dispatcher.PushFrame(loop);
        timeout.Stop();
        CompositionTarget.Rendering -= Stand;
        var (x, y) = window.View.ToWorld(mouse.X, mouse.Y);
        var (beforeX, beforeY) = start.ToWorld(mouse.X, mouse.Y);
        Check(Math.Abs(window.View.Scale - .5 * Math.Exp(.3)) < 1e-9 && Math.Abs(x - beforeX) < 1e-6 && Math.Abs(y - beforeY) < 1e-6, "touchpad: a pinch zooms about the mouse");
        var pinched = window.View;
        window.Turn(12, ModifierKeys.None, time += 10, mouse);
        Check(Near(window.View, pinched.Scale, pinched.X, pinched.Y + 10), "touchpad: the fingers move the field right after a pinch, and the pinch stays");

        // Windows says whose the turn is, whatever its size
        window.View = start;
        window.Turn(120, ModifierKeys.None, time += 1000, mouse, touchpad: true);
        window.Turn(12, ModifierKeys.None, time += 8, mouse, touchpad: true);
        Check(Near(window.View, .5, 40, 170) && !window.Zooming, $"touchpad: named by Windows, a whole notch of the fingers moves the field, once ({window.View})");
        window.View = start;
        window.Turn(30, ModifierKeys.None, time += 8, mouse, touchpad: false);
        Check(Math.Abs(window.View.Scale - .5 * Math.Exp(.0375)) < 1e-9, "touchpad: named by Windows, a mouse with a fine wheel zooms");

        // What stands under the still mouse is another layer now
        var session = window.Session;
        var rect = session.RectOf("open-audio");
        window.View = start;
        var above = start.ToView(rect.X + rect.Width / 2, rect.Y - 30);
        mouse = new Point(above.X, above.Y);
        window.PointAt(mouse);
        bool none = surface.Cursor is null && window.Hovered is null;
        Stroke(-36);
        Check(none && window.Hovered == "open-audio", $"touchpad: the layer that came under the mouse is the one pointed at ({window.Hovered})");
        session.Select("open-audio");
        var held = window.View;
        window.StartDrag("open-audio", Grip.None, mouse);
        window.DragTo(mouse + new Vector(20, 0), ModifierKeys.Alt);
        Stroke(-60);
        window.Sideways(60, time += 8, mouse);
        window.Release();
        Check(window.View == held && session.RectOf("open-audio") == rect with { X = rect.X + 40 }, $"touchpad: the field waits while a layer is held ({session.RectOf("open-audio")})");
        session.Undo();  // or the window asks whether to save
        window.Close();
    }
}

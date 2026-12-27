using System.IO;
using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-106: the pink handles of an even row, and what they do. The arithmetic is checked in CoreTests/SmartSelectionTests.cs.
internal static partial class Program
{
    static void CheckSmartHandles()
    {
        CheckSmartTools();
        CheckSmartWindow();
    }

    static (EditorSession Session, List<string> Keys) SmartRow(PixelRect[] rects)
    {
        var session = new EditorSession(StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"))));
        session.ShowScreen("home");
        List<string> keys = [.. rects.Select(rect => session.AddLayer("button", rect))];
        session = new EditorSession(session.Document);
        session.SelectMany(keys);
        return (session, keys);
    }

    static PixelRect[] RowOf(int count) => [.. Enumerable.Range(0, count).Select(i => new PixelRect(40 + i * 120, 600, 100, 50))];

    static void CheckSmartTools()
    {
        foreach (double zoom in new[] { .5, 1, 2 })
        {
            var (s, keys) = SmartRow(RowOf(4));
            string untouched = s.Document.Serialize();
            var camera = new Camera(zoom, 30, 20);
            ICanvasTool? Press(double x, double y, bool shift = false, bool ctrl = false)
            {
                var at = camera.ToView(x, y);
                return CanvasInput.Press(s, camera, ToolChoice.Move, at.X, at.Y, false, shift, ctrl: ctrl).Tool;
            }
            void To(ICanvasTool tool, double x, double y, bool shift = false) { var at = camera.ToView(x, y); tool.Update(camera, at.X, at.Y, shift, false); }
            SmartHandle? Over(double x, double y) { var at = camera.ToView(x, y); return CanvasInput.Hover(s, camera, at.X, at.Y).Smart; }
            int[] Xs() => [.. keys.Select(key => s.RectOf(key).X)];

            Check(Over(150, 625) is { Axis: LayerAxis.Horizontal, Slot: 0 } && Over(270, 625) is { Slot: 1, Axis: not null } && (zoom < 1 ? Over(90, 625) is null : Over(90, 625) is { Axis: null, Slot: 0 }) &&
                Over(65, 610) is null, $"zoom {zoom}: a bar in each gap, a ring on each button large enough");
            using (var gap = (SmartGapTool)Press(270, 625)!)
            {
                To(gap, 274, 625);
                To(gap, 290, 660);
                Check(gap.Gap == 40 && !s.CanUndo && gap.Preview!.Rects()[keys[3]].X == 460 && gap.Preview!.Rects()[keys[0]].X == 40, $"zoom {zoom}: the bar previews one gap everywhere");
                To(gap, 293, 625, shift: true);
                Check(gap.Gap == 40, "with Shift by 10 px");
                To(gap, 0, 625);
                Check(gap.Gap == 0 && gap.Preview!.Rects()[keys[3]].X == 340, "no closer than touching");
                To(gap, 274, 625);
                ((ICanvasTool)gap).Release();
                ((ICanvasTool)gap).Release();
                Check(Xs().SequenceEqual([40, 164, 288, 412]) && s.Selected.Count == 4 && s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched, $"zoom {zoom}: 20 → 24, one undo step");
            }
            using (var gap = (SmartGapTool)Press(270, 625)!) { To(gap, 300, 625); To(gap, 270, 625); gap.Commit(); }
            using (var gap = (SmartGapTool)Press(270, 625)!) To(gap, 300, 625);
            Check(!s.CanUndo && s.Document.Serialize() == untouched, "back at the start or cancelled: no step");
            if (zoom < 1) { Check(Press(90, 625) is MoveResizeTool, "a small button is moved by its middle"); continue; }

            using (var order = (SmartOrderTool)Press(90, 625)!)
            {
                To(order, 350, 625);
                Check(order.Target == 3 && !s.CanUndo && s.Document.Serialize() == untouched, "the ring over C's far half: the place behind C, nothing moves yet");
                order.Release();
            }
            Check(Xs().SequenceEqual([280, 40, 160, 400]) && s.Marked.SequenceEqual([keys[0]]) && s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched, "A behind C, one undo step, A stays marked");
            s.ClearMarks();
            using (var order = (SmartOrderTool)Press(90, 625, ctrl: true)!)
            {
                To(order, 450, 625);
                Check(order.Other == 3, "with Ctrl the button under the mouse");
                order.ControlChanged(camera, false);
                order.ControlChanged(camera, true);
                order.Release();
            }
            Check(Xs().SequenceEqual([400, 160, 280, 40]) && s.Undo() && !s.CanUndo, "Ctrl: A and D change places");
            using (var order = (SmartOrderTool)Press(90, 625, ctrl: true)!) { To(order, 700, 300); order.Release(); }
            using (var order = (SmartOrderTool)Press(90, 625)!) To(order, 450, 625);
            using (var order = (SmartOrderTool)Press(90, 625)!) { To(order, 130, 625); order.Release(); }
            using (var lost = Press(90, 625)!) Check(!lost.CommitOnLostCapture, "a lost mouse drops the new order");
            Check(!s.CanUndo && s.Document.Serialize() == untouched, "swapped with nothing, cancelled or let go in its place: no step");

            // A marked one is resized by its own side, and the frame around them all gives way to it
            s.ClearMarks();
            Check(SceneLayout.GripAt(s, camera, camera.ToView(500, 610).X, camera.ToView(500, 610).Y) != Grip.None && Press(257, 611) is MoveResizeTool, "nothing marked: the common frame is held, a side inside is not");
            s.Mark([keys[1]]);
            using (var size = (SmartSizeTool)Press(260, 611)!)
            {
                To(size, 281, 611);
                Check(size.Rect.Width == 124 && size.Preview!.Guides.X == 284, "it snaps to a button elsewhere on the page");
                To(size, 293, 611);
                Check(size.Rect.Width == 133 && size.Preview!.Rects()[keys[2]].X == 313 && size.Preview!.Rects()[keys[0]].X == 40 && !s.CanUndo, $"zoom {zoom}: the side follows the mouse, the row makes room");
                ((ICanvasTool)size).Release();
                Check(Xs().SequenceEqual([40, 160, 313, 433]) && s.Marked.SequenceEqual([keys[1]]) && s.Undo() && !s.CanUndo && s.Document.Serialize() == untouched, $"zoom {zoom}: one undo step, the mark stays");
            }
            using (var size = (SmartSizeTool)Press(160, 611)!) { To(size, 137, 611); size.Commit(); }
            Check(Xs().SequenceEqual([17, 137, 280, 400]) && s.Undo(), "by the left side: those before it move");
            using (var size = (SmartSizeTool)Press(260, 611)!)
            {
                var at = camera.ToView(270, 611);
                size.Update(camera, at.X, at.Y, false, true);
                Check(size.Rect == new PixelRect(150, 600, 120, 50) && size.Preview!.Rects()[keys[0]].X == 30 && size.Preview!.Rects()[keys[2]].X == 290, "Alt: from the middle");
                size.Update(camera, at.X, at.Y, true, false);
                Check(size.Rect.Width == 110 && size.Rect.Height == 55, "Shift: the proportions stay");
            }
            using (var size = (SmartSizeTool)Press(210, 650)!) { To(size, 210, 673); Check(size.Rect.Height == 73, "higher"); To(size, 210, 651); Check(size.Rect.Height == 50 && size.Preview!.Guides.Y == 650, "back at the height of its neighbours it snaps"); }
            using (var size = (SmartSizeTool)Press(260, 611)!) { To(size, 283, 611); To(size, 260, 611); size.Commit(); }
            using (var size = (SmartSizeTool)Press(260, 611)!) To(size, 283, 611);
            Check(!s.CanUndo && s.Document.Serialize() == untouched, "back at its size or cancelled: no step");
            using (var bar = Press(270, 625)!) Check(bar is SmartGapTool, "the bar beside a marked one is still a bar");
            Check(SceneLayout.GripAt(s, camera, camera.ToView(500, 640).X, camera.ToView(500, 640).Y) == Grip.None, "marked: the frame around them all is not held");
            s.Mark([keys[1], keys[2]]);
            using (var size = (SmartSizeTool)Press(380, 611)!)
            {
                To(size, 420, 611);
                Check(size.Rect.Width == 120 && size.Preview!.Rects()[keys[2]].Right == 420 && size.Preview!.Rects()[keys[1]].Width == 120 && size.Preview!.Rects()[keys[0]].X == 40, "two marked: both grow and the side keeps to the mouse");
            }
            s.ClearMarks();

            // Clicks mark
            using (var click = Press(90, 625)!) click.Release();
            using (var click = Press(330, 625, shift: true)!) click.Release();
            Check(s.Marked.SequenceEqual([keys[0], keys[2]]) && !s.CanUndo && s.Selected.Count == 4, "a click marks, Shift+click marks one more");
            using (var order = (SmartOrderTool)Press(330, 625)!) { To(order, 480, 625); order.Release(); }
            Check(Xs().SequenceEqual([280, 40, 400, 160]) && s.Undo() && !s.CanUndo, "marked ones go together");
            using (var stale = (SmartOrderTool)Press(90, 625)!)
            {
                To(stale, 450, 625);
                s.Select(keys[0]);
                stale.Commit();
            }
            Check(!s.CanUndo && Over(90, 625) is null, "a gesture of another selection does nothing, one layer has no handles");
        }

        // A grid: gaps each way, a place at the end of a line
        var (g, cells) = SmartRow([.. Enumerable.Range(0, 5).Select(i => new PixelRect(40 + i % 3 * 120, 500 + i / 3 * 80, 100, 60))]);
        var one = new Camera(1, 0, 0);
        Check(SmartHandles.At(g, one, 150, 530) is { Axis: LayerAxis.Horizontal, Slot: 0 } && SmartHandles.At(g, one, 90, 570) is { Axis: LayerAxis.Vertical, Slot: 0 } &&
            SmartHandles.At(g, one, 330, 570) is null, "grid: bars each way, none where no button stands below");
        using (var down = CanvasInput.Press(g, one, ToolChoice.Move, 90, 570, false, false).Tool!) { down.Update(one, 300, 580, false, false); down.Release(); }
        Check(g.RectOf(cells[4]) == new PixelRect(160, 590, 100, 60) && g.RectOf(cells[2]) == new PixelRect(280, 500, 100, 60) && g.Undo(), "grid: the gap of the lines alone");
        using (var order = CanvasInput.Press(g, one, ToolChoice.Move, 210, 610, false, false).Tool!) { order.Update(one, 45, 530, false, false); order.Release(); }
        Check(g.RectOf(cells[4]) == new PixelRect(40, 500, 100, 60) && g.RectOf(cells[2]) == new PixelRect(40, 580, 100, 60) && g.RectOf(cells[3]) == new PixelRect(160, 580, 100, 60), "grid: to the front, the last of the line goes to the next one");
    }

    static void CheckSmartWindow()
    {
        var window = new EditorWindow { View = new Camera(1, 0, 0) };
        var w = window.Session;
        List<string> keys = [.. RowOf(4).Select(rect => w.AddLayer("button", rect))];
        string untouched = w.Document.Serialize();
        w.SelectMany(keys);
        FieldPair Gaps() => window.InspectorPanel.Sections.SelectMany(section => section.Rows).OfType<FieldPair>().First(pair => pair.LeftValue is "20" or "30" or "24" && pair.RightValue == "—");
        SKBitmap Painted(Point? mouse)
        {
            if (mouse is { } at) window.PointAt(at);
            var picture = new SKBitmap(1280, 800);
            using var canvas = new SKCanvas(picture);
            window.Paint(canvas);
            return picture;
        }
        bool Pink(SKBitmap picture, int x, int y) => picture.GetPixel(x, y) is var p && p == Palette.Handle;
        using (var away = Painted(new(900, 200))) Check(!Pink(away, 150, 625) && !Pink(away, 84, 625), "the mouse elsewhere: no handles over the buttons");
        using (var over = Painted(new(60, 605))) Check(Pink(over, 150, 625) && Pink(over, 390, 625) && Pink(over, 84, 625) && !Pink(over, 90, 625), "over the row: a bar in the gaps, a ring open in its middle");

        window.Press(new(270, 625), ModifierKeys.None);
        window.DragTo(new(280, 625), ModifierKeys.None);
        using (var held = Painted(null)) Check(Pink(held, 285, 625) && Gaps().LeftValue == "30" && w.Document.Serialize() == untouched, "the bar held: buttons and the gap in the inspector follow");
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(Gaps().LeftValue == "20" && w.Document.Serialize() == untouched && w.Selected.Count == 4, "Esc: the row and the inspector are back");
        window.Press(new(270, 625), ModifierKeys.None);
        window.DragTo(new(274, 625), ModifierKeys.None);
        window.Release();
        Check(w.RectOf(keys[3]).X == 412 && Gaps().LeftValue == "24" && window.EditKey(Key.Z, ModifierKeys.Control) && w.Document.Serialize() == untouched, "let go: gaps of 24, Ctrl+Z brings 20 back");

        w.SelectMany(keys);
        window.Press(new(90, 625), ModifierKeys.None);
        window.DragTo(new(450, 625), ModifierKeys.None);
        using (var held = Painted(null)) Check(w.Document.Serialize() == untouched && Pink(held, 450, 625), "the ring held: the row waits, the ring follows the mouse");
        window.ChangeModifiers(ModifierKeys.Control);
        window.DragTo(new(451, 625), ModifierKeys.Control);
        window.Release();
        Check(w.RectOf(keys[0]).X == 400 && w.RectOf(keys[3]).X == 40 && w.RectOf(keys[1]).X == 160 && window.EditKey(Key.Z, ModifierKeys.Control) && w.Document.Serialize() == untouched, "Ctrl pressed on the way: swapped");

        w.SelectMany(keys);
        window.Press(new(210, 625), ModifierKeys.None);
        window.Release();
        using (var away = Painted(new(900, 200))) Check(w.Marked.SequenceEqual([keys[1]]) && Pink(away, 210, 625) && !Pink(away, 84, 625), "a click fills the ring, and it stays while the mouse is away");
        window.EditKey(Key.D, ModifierKeys.Control);
        Check(w.Selected.Count == 5 && w.RectOf(keys[2]).X == 400 && w.RectOf(w.Marked[0]).X == 280, "Ctrl+D: a copy right after it");
        window.EditKey(Key.Delete, ModifierKeys.None);
        Check(w.Document.Serialize() == untouched && w.Selected.Count == 4, "Delete: only the marked copy goes, the row closes up");

        w.SelectMany(keys);
        window.Press(new(210, 625), ModifierKeys.None);
        window.Release();
        bool White(SKBitmap picture, int x, int y) => picture.GetPixel(x, y) == SKColors.White;
        using (var marked = Painted(new(900, 200))) Check(White(marked, 160, 600) && White(marked, 260, 650) && !White(marked, 40, 600) && !White(marked, 500, 650), "marked: the white points stand on it, not on the frame around the row");
        window.Press(new(260, 611), ModifierKeys.None);
        window.DragTo(new(293, 611), ModifierKeys.None);
        using (var held = Painted(null)) Check(White(held, 293, 600) && Pink(held, 226, 661) && w.Document.Serialize() == untouched, "its side held: the points and the size below follow");
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(w.Document.Serialize() == untouched && w.Marked.Count == 1, "Esc in the gesture: the size is back, the mark stays");
        window.Press(new(260, 611), ModifierKeys.None);
        window.DragTo(new(293, 611), ModifierKeys.None);
        window.Release();
        Check(w.RectOf(keys[1]).Width == 133 && w.RectOf(keys[3]).X == 433 && window.EditKey(Key.Z, ModifierKeys.Control) && w.Document.Serialize() == untouched, "let go: the row made room, Ctrl+Z brings it back");

        for (int i = 2; i < 4; i++) w.SetRect(keys[i], w.RectOf(keys[i]) with { X = 40 + (i - 2) * 120, Y = 680 });
        w.SelectMany(keys);
        string grid = w.Document.Serialize();
        bool Shows(string across, string down) => window.InspectorPanel.Sections.SelectMany(section => section.Rows).OfType<FieldPair>().Any(pair => pair.LeftValue == across && pair.RightValue == down);
        Check(Shows("20", "30"), "a grid: the inspector has the gaps across and down");
        window.Press(new(90, 665), ModifierKeys.None);
        window.DragTo(new(90, 669), ModifierKeys.None);
        Check(Shows("20", "34") && w.Document.Serialize() == grid, "a grid held by a bar: the inspector follows, the document waits");
        window.Release();
        Check(Shows("20", "34") && w.RectOf(keys[2]).Y == 684 && w.RectOf(keys[3]).Y == 684, "let go: both buttons of the lower line moved");
        window.Close();
    }
}

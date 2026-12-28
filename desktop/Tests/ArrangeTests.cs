using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;

// 05-003: move and resize on the canvas. Input → expected result as written in docs/history/05-003-move-resize.md.
internal static partial class Program
{
    static void CheckMoveResize(Document home)
    {
        // The arithmetic: whole pixels, the held sides follow, the rest stays
        var r = new PixelRect(112, 218, 172, 66);
        Check(LayerGeometry.Resize(r, Grip.Right, 10.4, 3) == r with { Width = 182 }, "right side +10.4 px → width +10, nothing else");
        Check(LayerGeometry.Resize(r, Grip.Left | Grip.Top, 12, -4) == new PixelRect(124, 214, 160, 70),
            "top-left corner: the opposite corner stays");
        var ratio = LayerGeometry.Resize(r, Grip.Right | Grip.Bottom, 86, 0, keepRatio: true);
        Check(ratio.Width == 258 && ratio.Height == 99 && ratio.X == r.X && ratio.Y == r.Y, $"Shift on a corner keeps the proportions ({ratio})");
        var center = LayerGeometry.Resize(r, Grip.Right, 10, 0, fromCenter: true);
        Check(center == new PixelRect(102, 218, 192, 66), $"Alt resizes from the centre ({center})");
        Check(LayerGeometry.Resize(r, Grip.Left, 500, 0) == new PixelRect(283, 218, 1, 66),
            "past the opposite side the width stops at 1 px, no flip");
        Check(LayerGeometry.Move(r, 7.6, -0.4) == r with { X = 120 } && LayerGeometry.Move(r, 9, 4, oneAxis: true) == r with { X = 121 },
            "a move of 7.6 px lands on +8; Shift keeps the longer axis");
        Reject(() => home.WithRect("mute", new PixelRect(0, 0, 0, 10)), "a control of width 0");

        // The session: a gesture is one step, the arrows in a row one step, undo and redo keep the selection
        var clock = new ManualClock();
        var session = new EditorSession(home, clock);
        var start = session.RectOf("mute");
        session.Select("mute");
        session.BeginGesture();
        for (int i = 1; i <= 5; i++) session.SetRect("mute", start with { X = start.X + i * 4 });
        session.EndGesture();
        var moved = session.RectOf("mute");
        bool undone = session.Undo() && session.RectOf("mute") == start && !session.CanUndo;
        bool redone = session.Redo() && session.RectOf("mute") == moved && session.Selection == "mute";
        Check(moved.X == start.X + 20 && undone && redone, "a drag of five moves is one undo step; undo and redo keep Mute selected");
        session.Undo();
        session.Nudge(1, 0);
        clock.Milliseconds += 400;
        session.Nudge(1, 0);
        clock.Milliseconds += 400;
        session.Nudge(0, 10);
        bool oneStep = session.RectOf("mute") == start with { X = start.X + 2, Y = start.Y + 10 } && session.Undo() &&
            session.RectOf("mute") == start && !session.CanUndo;
        Check(oneStep, "three arrow presses in a row are one step");
        session.BeginGesture();
        session.SetRect("mute", start with { X = start.X + 9 });
        session.SetRect("mute", start);
        session.EndGesture();
        Check(!session.CanUndo, "a drag back to the start leaves no step");
        Check(home.Snapshot().ToJsonString() == Document.Read(home.Serialize()).Snapshot().ToJsonString() &&
            session.Document != home, "edits make a new document; the opened one stays as it was");
        session.SetMode(EditorMode.Logic);
        Reject(() => session.SetRect("mute", start with { X = 0 }), "a move in Logic");
        session.SetMode(EditorMode.Design);
        session.StartTry();
        Reject(() => session.SetRect("mute", start with { X = 0 }), "a move in Try");
        session.StopTry();

        // The window: the same drag at 50, 100 and 200 % lands on whole pixels, the pointer's way divided by the zoom
        var window = new EditorWindow();
        var w = window.Session;
        var mute = w.RectOf("mute");
        var results = new List<string>();
        foreach (double scale in new[] { 0.5, 1.0, 2.0 })
        {
            window.View = new Camera(scale, 40, 30);
            var (mx, my) = ((mute.X + 20) * scale + 40, (mute.Y + 20) * scale + 30);
            w.Select("mute");
            window.StartDrag("mute", Grip.None, new System.Windows.Point(mx, my));
            window.DragTo(new System.Windows.Point(mx + 1, my + 1), System.Windows.Input.ModifierKeys.None);
            bool still = w.RectOf("mute") == mute;
            window.DragTo(new System.Windows.Point(mx + 33.3, my - 17.7), System.Windows.Input.ModifierKeys.Alt);
            window.EndDrag();
            var got = w.RectOf("mute");
            var want = mute with
            {
                X = mute.X + (int)Math.Round(33.3 / scale, MidpointRounding.AwayFromZero),
                Y = mute.Y + (int)Math.Round(-17.7 / scale, MidpointRounding.AwayFromZero)
            };
            results.Add($"{scale:P0} {got.X},{got.Y}");
            Check(still && got == want, $"at {scale:P0} an unsnapped Alt drag of 33.3, −17.7 px moves Mute to {got.X}, {got.Y}: whole pixels, a 1 px wobble does nothing");
            w.Undo();
        }
        Check(w.RectOf("mute") == mute && !w.CanUndo, "each drag was one step: three undos bring Mute back");

        // The pointer moves the preview and the existing inspector fields, without building a document per event.
        window.View = new Camera(1, 0, 0);
        var initial = w.Document;
        var layerRows = (System.Windows.Controls.ItemsControl)window.FindName("LayerRows");
        var rows = (IReadOnlyList<SideRow>)layerRows.ItemsSource;
        w.Select("card");
        Check(ReferenceEquals(rows, layerRows.ItemsSource) && rows.Single(row => row.Selected).Key == "card",
            "selection updates the layer highlight without rebuilding the WPF list");
        w.Select("mute");
        var position = (FieldPair)window.InspectorPanel.Sections[0].Rows[0];
        int changes = 0;
        void CountChange() => changes++;
        w.Changed += CountChange;
        window.StartDrag("mute", Grip.None, new System.Windows.Point(200, 240));
        for (int i = 3; i <= 100; i++)
            window.DragTo(new System.Windows.Point(200 + i, 240 - i), System.Windows.Input.ModifierKeys.Alt);
        Check(ReferenceEquals(initial, w.Document) && changes == 0 &&
            ReferenceEquals(position, window.InspectorPanel.Sections[0].Rows[0]) &&
            position.LeftValue == (mute.X + 100).ToString() && position.RightValue == (mute.Y - 100).ToString(),
            "drag previews 98 pointer moves in the live inspector without replacing the document or the inspector rows");
        window.EndDrag();
        Check(changes == 1 && ReferenceEquals(rows, layerRows.ItemsSource) &&
            ReferenceEquals(position, window.InspectorPanel.Sections[0].Rows[0]) &&
            window.InspectorPanel.Code.Contains($"[{mute.X + 100}, {mute.Y - 100}, {mute.Width}, {mute.Height}]") &&
            w.RectOf("mute") == mute with { X = mute.X + 100, Y = mute.Y - 100 } &&
            w.Undo() && w.RectOf("mute") == mute && !w.CanUndo, "release commits once, and undo restores the original");
        w.Changed -= CountChange;
        var size = (FieldPair)window.InspectorPanel.Sections[1].Rows[0];
        window.StartDrag("mute", Grip.Right, new System.Windows.Point(mute.Right, mute.Y + 10));
        window.DragTo(new System.Windows.Point(mute.Right + 32, mute.Y + 10), System.Windows.Input.ModifierKeys.None);
        Check(size.LeftValue == (mute.Width + 32).ToString() && w.RectOf("mute") == mute,
            "resize previews the width in the inspector before committing");
        window.EditKey(System.Windows.Input.Key.Escape, System.Windows.Input.ModifierKeys.None);
        Check(size.LeftValue == mute.Width.ToString() && w.RectOf("mute") == mute && !w.CanUndo,
            "cancelled preview restores the inspector and keeps history unchanged");
        window.StartDrag("mute", Grip.None, new System.Windows.Point(200, 240));
        window.DragTo(new System.Windows.Point(250, 240), System.Windows.Input.ModifierKeys.None);
        window.DragTo(new System.Windows.Point(200, 240), System.Windows.Input.ModifierKeys.None);
        window.EndDrag();
        Check(w.RectOf("mute") == mute && !w.CanUndo, "returning the preview to its start commits no step");

        // Preview and committed canvas must agree even where Mute overlaps the layers above and below it.
        using (var preview = new CanvasRenderer.DragPreview(w, "mute"))
        {
            preview.Rect = new PixelRect(330, 225, 220, 80);
            using var bitmap = new SkiaSharp.SKBitmap(1280, 800);
            using var canvas = new SkiaSharp.SKCanvas(bitmap);
            CanvasRenderer.Draw(canvas, w, window.View, null, drag: preview);
            var committed = new EditorSession(w.Document.WithRect("mute", preview.Rect));
            committed.Select("mute");
            using var expected = Render(committed, EditorMode.Design);
            Check(bitmap.Bytes.SequenceEqual(expected.Bytes), "preview matches the committed canvas, including overlap and the selection frame");
        }

        // A grip under the pointer: the right side of the selected Mute at 100 %
        window.View = new Camera(1, 0, 0);
        w.Select("mute");
        var side = SceneLayout.GripAt(w, window.View, mute.Right + 2, mute.Y + mute.Height / 2.0);
        var corner = SceneLayout.GripAt(w, window.View, mute.X - 3, mute.Bottom + 3);
        var middle = SceneLayout.GripAt(w, window.View, mute.X + mute.Width / 2.0, mute.Y + mute.Height / 2.0);
        Check(side == Grip.Right && corner == (Grip.Left | Grip.Bottom) && middle == Grip.None,
            $"the frame's grips: right side {side}, bottom-left corner {corner}, middle {middle}");
        CheckFramePoints(window, mute);
        window.StartDrag("mute", side, new System.Windows.Point(mute.Right, mute.Y + 10));
        window.DragTo(new System.Windows.Point(mute.Right + 24, mute.Y + 40), System.Windows.Input.ModifierKeys.None);
        window.EndDrag();
        Check(w.RectOf("mute") == mute with { Width = mute.Width + 23 }, "right side snaps to Title centre at x=307 without changing the height");

        // Esc mid-drag puts Mute back and leaves no new step; the arrows nudge by 1 and 10
        int before = UndoDepth(w);
        window.StartDrag("mute", Grip.None, new System.Windows.Point(200, 240));
        window.DragTo(new System.Windows.Point(260, 300), System.Windows.Input.ModifierKeys.None);
        bool handled = window.EditKey(System.Windows.Input.Key.Escape, System.Windows.Input.ModifierKeys.None);
        Check(handled && !window.Dragging && w.RectOf("mute") == mute with { Width = mute.Width + 23 } && UndoDepth(w) == before,
            "Esc during a drag puts Mute back, no step added");
        var here = w.RectOf("mute");
        window.EditKey(System.Windows.Input.Key.Right, System.Windows.Input.ModifierKeys.None);
        window.EditKey(System.Windows.Input.Key.Down, System.Windows.Input.ModifierKeys.Shift);
        Check(w.RectOf("mute") == here with { X = here.X + 1, Y = here.Y + 10 }, "→ moves 1 px, Shift+↓ 10 px");
        // Two presses are one step or two by the time between them; the session's checks above have the clock for it
        for (int steps = UndoDepth(w) - before; steps > 0; steps--) window.EditKey(System.Windows.Input.Key.Z, System.Windows.Input.ModifierKeys.Control);
        Check(w.RectOf("mute") == here && w.Selection == "mute", "Ctrl+Z: the arrows undone, the resize stays");
        window.EditKey(System.Windows.Input.Key.Z, System.Windows.Input.ModifierKeys.Control);
        Check(w.RectOf("mute") == mute && w.Selection == "mute", "Ctrl+Z again: the resize undone");
        window.EditKey(System.Windows.Input.Key.Z, System.Windows.Input.ModifierKeys.Control | System.Windows.Input.ModifierKeys.Shift);
        Check(w.RectOf("mute") == here, "Ctrl+Shift+Z redoes the resize");
        w.SetMode(EditorMode.Logic);
        Check(!window.EditKey(System.Windows.Input.Key.Right, System.Windows.Input.ModifierKeys.None) && w.RectOf("mute") == here &&
            SceneLayout.GripAt(w, window.View, here.Right + 2, here.Y + 5) == Grip.None, "Logic: no arrows, no grips");
        window.Close();
    }

    // The points on the selection's corners (05-060): larger with the zoom and beside the mouse, and taken where they are seen
    static void CheckFramePoints(EditorWindow window, PixelRect mute)
    {
        double[] zooms = [.2, .46, 1, 1.5, 4];
        var far = zooms.Select(zoom => FramePoints.Size(zoom, 200, FramePoints.Reach)).ToArray();
        Check(far.SequenceEqual([9, 9, 11, 13, 13]), $"points by zoom, from 9 to 13: {string.Join(", ", far)}");
        var closer = new double[] { 40, 24, 15, 6, 0 }.Select(distance => FramePoints.Size(1, 200, distance)).ToArray();
        Check(closer.SequenceEqual([11, 11, 13.75, 16.5, 16.5]), $"a point grows by half as the mouse comes near: {string.Join(", ", closer)}");
        Check(FramePoints.Size(1, 18, 40) == 6 && FramePoints.Size(1, 3, 40) == 5, "a small layer keeps smaller points");
        Check(zooms.All(zoom =>
        {
            // The layer's corner stands at 200, 200 on the canvas; the mouse is on the outer corner of its point
            var view = new Camera(zoom, 200 - mute.X * zoom, 200 - mute.Y * zoom);
            double half = FramePoints.Size(zoom, Math.Min(mute.Width, mute.Height) * zoom, 0) / 2 - .01;
            return SceneLayout.GripAt(window.Session, view, 200 - half, 200 - half) == (Grip.Left | Grip.Top);
        }), "a point is taken by any part of it at every zoom");

        int White(System.Windows.Point at)
        {
            window.PointAt(at);
            using var bitmap = new SkiaSharp.SKBitmap(1280, 800);
            using (var canvas = new SkiaSharp.SKCanvas(bitmap)) window.Paint(canvas);
            int white = 0;
            for (int y = (int)mute.Y - 9; y <= mute.Y; y++)
                for (int x = (int)mute.X - 9; x <= mute.X; x++)
                    if (bitmap.GetPixel(x, y) == SkiaSharp.SKColors.White) white++;
            return white;
        }
        int away = White(new(mute.X + mute.Width / 2.0, mute.Y + mute.Height / 2.0)), beside = White(new(mute.X - 4, mute.Y - 4));
        int back = White(new(mute.X + mute.Width / 2.0, mute.Y + mute.Height / 2.0));
        Check(beside > away && away > 0 && back == away, $"the point grows beside the mouse and goes back: {away}, {beside}, {back} white pixels");
    }

    // How many undos the session has left (it counts them by undoing, then redoes all back)
    static int UndoDepth(EditorSession session)
    {
        int n = 0;
        while (session.Undo()) n++;
        for (int i = 0; i < n; i++) session.Redo();
        return n;
    }
}

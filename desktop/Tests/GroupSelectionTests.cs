using System.IO;
using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;
using Editor.Windows;
using SkiaSharp;

// 05-010: several layers at once. Input → expected result as written in docs/history/05-010-group-selection.md.
internal static partial class Program
{
    static void CheckGroupSelection(Document home)
    {
        string[] Order(EditorSession s, string screen) => s.Screen(screen).Layers.Select(l => l.Key).ToArray();
        static PixelRect By(PixelRect r, int dx, int dy) => r with { X = r.X + dx, Y = r.Y + dy };

        // The document: a group is one edit, checked whole
        var muteRect = new EditorSession(home).RectOf("mute");
        string untouched = home.Serialize();
        Reject(() => home.WithRects(new Dictionary<string, PixelRect> { ["mute"] = By(muteRect, 5, 5), ["volume"] = new(0, 0, 0, 10) }),
            "one bad rect rejects the whole group");
        Check(home.Serialize() == untouched, "a rejected group leaves the document as it was");
        Reject(() => home.DeleteLayers(["mute", "missing"]), "a group with an unknown layer");
        Check(home.StepLayers(["card", "title"], true).Snapshot()["layers"]!.AsArray().Select(l => (string)l!["key"]!)
                .SequenceEqual(["mute", "card", "title", "volume"]) &&
            home.StepLayers(["mute", "volume"], true).SameOrder(home), "a group steps over its neighbour together and stops at the front");

        // The session: the set, its main layer and one undo step per command
        var clock = new ManualClock();
        var s = new EditorSession(home, clock);
        int notified = 0;
        s.Changed += () => notified++;
        s.Select("mute");
        s.ToggleSelection("volume");
        Check(s.Selected.SequenceEqual(["mute", "volume"]) && s.Selection == "volume", "Shift adds a layer, and it becomes the main one");
        notified = 0;
        s.SelectMany(["mute", "volume"], "volume");
        Check(notified == 0, "selecting the same group again refreshes nothing");
        s.ToggleSelection("volume");
        Check(s.Selected.SequenceEqual(["mute"]), "Shift on a selected layer takes it out");
        s.SelectAll();
        Check(s.Selected.Count == 4 && s.Selection == "mute", "Ctrl+A takes the whole page and keeps the main layer");
        s.SelectMany(["volume", "mute"]);
        var (mute, volume) = (s.RectOf("mute"), s.RectOf("volume"));
        Check(s.SelectionBounds == LayerGeometry.Bounds([mute, volume]), "the group has a common frame");
        s.Nudge(1, 0);
        clock.Milliseconds += 400;
        s.Nudge(0, 10);
        Check(s.RectOf("mute") == By(mute, 1, 10) && s.RectOf("volume") == By(volume, 1, 10) &&
            s.Undo() && !s.CanUndo && s.RectOf("mute") == mute && s.RectOf("volume") == volume && s.Selected.Count == 2,
            "arrows move both layers; one undo returns both and keeps them selected");
        Check(s.Document.Serialize() == untouched, "undo restores the document byte for byte");
        s.DuplicateSelection();
        var copies = s.Selected;
        var made = copies.Select(key => s.Layer(key)!).ToList();
        Check(Order(s, "home").SequenceEqual(["card", "title", "mute", "volume", "mute-2", "volume-2"]) && s.Selection == "mute-2" &&
            s.RectOf("mute-2") == By(mute, 12, 12) &&
            s.Screen("home").Layers.Select(l => l.Data.Id("objectId")).Distinct().Count() == 6 &&
            s.Screen("home").Layers.Where(l => l.Data.FindId("controlId") is not null).Select(l => l.Data.Id("controlId")).Distinct().Count() == 4,
            "copies lie above the group in its order, with their own IDs, and become the selection");
        Check(s.Undo() && !s.CanUndo && s.Selection is null && s.Document.Serialize() == untouched, "one undo removes both copies");
        s.SelectMany(["card", "volume"]);
        Check(s.CanReorder(true) && s.CanReorder(false), "a split group can step either way");
        s.ReorderSelection(false);
        Check(Order(s, "home").SequenceEqual(["card", "title", "volume", "mute"]) && s.Undo() && !s.CanUndo, "the group steps backward as one undo step");
        s.SelectMany(["mute", "volume"]);
        Check(!s.CanReorder(true), "a group at the front cannot go further");
        s.DeleteSelection();
        Check(Order(s, "home").SequenceEqual(["card", "title"]) && s.Selection is null && s.Undo() && !s.CanUndo &&
            s.Document.Serialize() == untouched, "delete takes both layers; one undo restores them");

        // Links and screens
        var audio = new EditorSession(ReadSample("Audio.json").DuplicateLayer("open-audio").Document);
        string source = audio.Document.Serialize();
        var page = audio.Screen("home").Layers.Select(l => l.Key).ToList();
        audio.SelectMany(page, "open-audio");
        audio.DeleteSelection();
        Check(page.Count == 2 && audio.Document.Behavior!.Links.All(l => !page.Contains(l.Source)) && audio.Undo() && audio.Document.Serialize() == source,
            "deleting a group takes its links; one undo restores layers and links");
        audio.Select("open-audio");
        string other = audio.Screen("audio").Layers[0].Key;
        audio.ToggleSelection(other);
        Check(audio.Selected.SequenceEqual([other]) && audio.ActiveScreen == "audio", "Shift on another page starts a selection there");
        Reject(() => audio.SelectMany(["open-audio", other]), "a selection across pages");

        // Mouse in the window: press, move and release run the same code as the handlers
        var window = new EditorWindow();
        var w = window.Session;
        window.View = new Camera(1, 0, 0);
        // Past the points on the corners of the group's frame
        Point At(string key) { var r = w.RectOf(key); return new(r.X + 14, r.Y + 14); }
        void Click(Point at, ModifierKeys keys = ModifierKeys.None) { window.Press(at, keys); window.Release(); window.Release(); }
        Click(At("mute"));
        Click(At("volume"), ModifierKeys.Shift);
        var rows = (IReadOnlyList<SideRow>)((System.Windows.Controls.ItemsControl)window.FindName("LayerRows")).ItemsSource;
        Check(w.Selected.SequenceEqual(["mute", "volume"]) && rows.Count(r => r.Selected) == 2, "Shift+click selects both, the layer list too");
        Check(window.InspectorPanel.Line!.Contains('2') && ((FieldPair)window.InspectorPanel.Sections[0].Rows[0]).LeftValue == w.SelectionBounds!.Value.X.ToString() &&
            window.InspectorPanel.Sections.SelectMany(x => x.Rows).OfType<FieldPair>().All(f => f.LeftProperty is null or InspectorModel.GapX) && SceneLayout.GripAt(w, window.View,
                w.SelectionBounds!.Value.Right, w.SelectionBounds!.Value.Bottom) == (Grip.Right | Grip.Bottom), "the card shows the count and the common frame; the frame's corner takes the group");
        var before = w.Document.Serialize();
        var from = At("mute");
        window.Press(from, ModifierKeys.None);
        window.DragTo(from + new Vector(40, 25), ModifierKeys.Alt);
        Check(!w.CanUndo && ((FieldPair)window.InspectorPanel.Sections[0].Rows[0]).LeftValue == (w.SelectionBounds!.Value.X + 40).ToString(),
            "the drag previews the group without editing");
        window.Release();
        Check(w.RectOf("mute") == By(mute, 40, 25) && w.RectOf("volume") == By(volume, 40, 25) && w.Selected.Count == 2 &&
            w.RectOf("card") == new EditorSession(home).RectOf("card"), "dragging one selected layer moves the group and nothing else");
        window.EditKey(Key.Z, ModifierKeys.Control);
        Check(!w.CanUndo && w.Document.Serialize() == before && w.Selected.Count == 2, "Ctrl+Z once returns the whole group");
        window.Press(from, ModifierKeys.None);
        window.DragTo(from + new Vector(40, 25), ModifierKeys.Alt);
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(!window.Dragging && !w.CanUndo && w.Selected.Count == 2, "Esc cancels the group drag and keeps the selection");
        window.Press(At("mute"), ModifierKeys.Shift);
        window.DragTo(At("mute") + new Vector(30, 4), ModifierKeys.Shift | ModifierKeys.Alt);
        window.Release();
        Check(w.RectOf("volume") == By(volume, 30, 0) && w.Selected.Count == 2 && w.Undo(), "Shift held through a drag keeps the axis and the group");
        Click(At("mute"), ModifierKeys.Shift);
        Check(w.Selected.SequenceEqual(["volume"]), "Shift+click without a movement takes the layer out");
        Click(At("mute"), ModifierKeys.Shift);
        Click(At("volume"));
        Check(w.Selected.SequenceEqual(["volume"]), "a plain click on a group leaves the clicked layer alone");

        // The selection decision belongs to a genuine release, even if the pointer moved below the drag threshold.
        Click(At("mute"), ModifierKeys.Shift);
        window.Press(At("mute"), ModifierKeys.Shift);
        window.DragTo(At("mute") + new Vector(2, 2), ModifierKeys.None);
        Check(w.Selected.Count == 2 && !w.CanUndo, "a pending Shift click keeps the group until release");
        window.Release();
        Check(w.Selected.SequenceEqual(["volume"]) && rows.Count(r => r.Selected) == 1 && !w.CanUndo,
            "a subthreshold release uses Shift at press and refreshes the layer list without editing");
        Click(At("mute"), ModifierKeys.Shift);
        foreach (var end in new Action[]
        {
            () => window.EditKey(Key.Escape, ModifierKeys.None),
            () => ((UIElement)window.FindName("Surface")).RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.LostMouseCaptureEvent }),
            () => { w.StartTry(); w.StopTry(); }
        })
        {
            window.Press(At("mute"), ModifierKeys.Shift);
            end();
            window.Release();
            Check(!window.Gesture && w.Selected.Count == 2 && !w.CanUndo && w.Document.Serialize() == before,
                "ending a pending click without a pointer release keeps the group and document");
        }

        // The frame: a touched layer is enough (05-138), either direction, at any zoom; the card behind them only whole
        var target = LayerGeometry.Bounds([mute, volume])!.Value;
        foreach (double scale in new[] { 0.5, 2.0 })
        {
            var camera = window.View = new Camera(scale, 30, 20);
            Point View(double x, double y) { var p = camera.ToView(x, y); return new(p.X, p.Y); }
            w.Select(null);
            // From the gap left of the page, so that the press does not land on a layer
            window.Press(View(-20, target.Y - 3), ModifierKeys.None);
            window.DragTo(View(target.Right + 3, target.Bottom + 3), ModifierKeys.None);
            bool waits = window.Marqueeing && w.Selection is null;
            window.Release();
            Check(waits && w.Selected.Order().SequenceEqual(["mute", "volume"]) && !w.CanUndo, $"a frame round Mute and Volume selects both on release at {scale:P0}");
            window.Press(View(-20, target.Bottom + 3), ModifierKeys.None);
            window.DragTo(View(target.Right - 3, target.Y + 3), ModifierKeys.None);
            window.Release();
            Check(w.Selected.Order().SequenceEqual(["mute", "volume"]), $"a frame that only touches Mute and Volume selects both at {scale:P0}");
            string[] Framed(double x, double y)
            {
                window.Press(View(-20, target.Y - 20), ModifierKeys.None);
                window.DragTo(View(x, y), ModifierKeys.None);
                window.Release();
                return [.. w.Selected.Order()];
            }
            var card = w.RectOf("card");
            Check(Framed(mute.X, mute.Y + 5).SequenceEqual(["card"]) && Framed(mute.X + 1, mute.Y + 5).SequenceEqual(["mute"]),
                $"the card alone is taken by a part, with a button on it caught it gives way, an edge is not enough at {scale:P0}");
            window.Press(View(-20, card.Y - 5), ModifierKeys.None);
            window.DragTo(View(card.Right + 5, card.Bottom + 5), ModifierKeys.None);
            window.Release();
            Check(w.Selected.Count == 4, $"covered whole the card is taken with what is on it at {scale:P0}");
            w.Select(null);
        }
        var view = window.View = new Camera(1, 0, 0);
        w.Select("title");
        window.Press(new(-20, target.Y - 3), ModifierKeys.Shift);
        window.DragTo(new(target.Right + 3, target.Bottom + 3), ModifierKeys.None);
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(!window.Marqueeing && w.Selected.SequenceEqual(["title"]), "Esc drops the frame and keeps the selection");
        window.Press(new(-20, target.Y - 3), ModifierKeys.Shift);
        window.DragTo(new(target.Right + 3, target.Bottom + 3), ModifierKeys.None);
        window.Release();
        Check(w.Selected.Order().SequenceEqual(["mute", "title", "volume"]), "with Shift the frame adds to the selection");
        Click(new(-20, 10), ModifierKeys.Shift);
        Check(w.Selected.Count == 3, "Shift+click on empty space keeps the group");
        window.Press(new(-20, 10), ModifierKeys.None);
        w.StartTry();
        Check(!window.Marqueeing, "Try drops the frame");
        w.StopTry();
        Click(new(-20, 10));
        Check(w.Selection is null, "a click on empty space clears the selection");

        // Only a shape gives way: a button with a label on it is taken together with the label
        var stacked = new EditorSession(Document.Create("landscape", "Stacked"));
        string button = stacked.AddLayer("button", new(200, 200, 200, 80)), label = stacked.AddLayer("label", new(210, 210, 60, 60));
        using (var frame = new MarqueeTool(stacked, new Camera(1, 0, 0), 150, 150, false))
        {
            frame.Update(new Camera(1, 0, 0), 240, 240);
            Check(frame.Keys.SequenceEqual([button, label]), "a button touched with the label on it: both are taken");
        }

        // Keys and the list
        window.EditKey(Key.A, ModifierKeys.Control);
        Check(w.Selected.Count == 4, "Ctrl+A in the window");
        window.PickLayer("title", ModifierKeys.None);
        window.PickLayer("volume", ModifierKeys.Shift);
        bool range = w.Selected.Order().SequenceEqual(["mute", "title", "volume"]);
        window.PickLayer("card", ModifierKeys.Shift);
        Check(range && w.Selected.Order().SequenceEqual(["card", "title"]), "Shift in the list selects a range from the first row");
        window.PickLayer("card", ModifierKeys.Control);
        Check(w.Selected.SequenceEqual(["title"]), "Ctrl in the list takes one layer out");
        w.SetMode(EditorMode.Logic);
        window.Press(At("mute"), ModifierKeys.Shift);
        Check(w.Selected.SequenceEqual(["title", "mute"]) && !window.Dragging && !window.EditKey(Key.A, ModifierKeys.Control), "Logic: Shift adds a layer, nothing is dragged");
        w.SetMode(EditorMode.Design);

        // Preview and committed canvas agree where the group is split by a still layer and starts outside the panel
        w.SetRect("card", w.RectOf("card") with { X = -60 });
        w.SelectMany(["card", "mute"]);
        using (var preview = new CanvasRenderer.DragPreview(w, w.Selected))
        {
            preview.Rect = By(preview.Start, 130, 45);
            using var bitmap = new SKBitmap(1280, 800);
            using var canvas = new SKCanvas(bitmap);
            CanvasRenderer.Draw(canvas, w, view, null, drag: preview);
            var committed = new EditorSession(w.Document.WithRects(preview.Rects()));
            committed.SelectMany(w.Selected);
            using var expected = new SKBitmap(1280, 800);
            using var second = new SKCanvas(expected);
            CanvasRenderer.Draw(second, committed, view, null);
            Check(bitmap.Bytes.SequenceEqual(expected.Bytes), "the group preview matches the committed canvas, stacking and frames included");
        }
        // The text boxes themselves, not only the rows behind them: a press refreshes the card with equal values first
        w.SelectMany(["volume", "mute"]);
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(1440, 900));
        root.Arrange(new Rect(0, 0, 1440, 900));
        root.UpdateLayout();
        string Shown() => Boxes((DependencyObject)window.InspectorPanel.FindName("PropSections")).First().Text;
        string shown = Shown();
        foreach (string main in new[] { "mute", "volume" })
        {
            window.Press(At(main), ModifierKeys.None);
            window.DragTo(At(main) + new Vector(40, 0), ModifierKeys.Alt);
            Check(Shown() == (w.SelectionBounds!.Value.X + 40).ToString() && shown == w.SelectionBounds!.Value.X.ToString(),
                $"the X box follows the group dragged by {main} ({shown} → {Shown()})");
            window.EditKey(Key.Escape, ModifierKeys.None);
        }
        window.Close();

        CheckGroupResize(home);

        // Across pages: the group keeps its arrangement, identity and links; one undo brings it home
        window = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.json"));
        w = window.Session;
        window.View = new Camera(1, 0, 0);
        w.Select("open-audio");
        w.DuplicateSelection();
        before = w.Document.Serialize();
        string[] group = ["open-audio-2", "open-audio"];
        w.SelectMany(group);
        var rects = group.ToDictionary(key => key, w.RectOf);
        int offset = w.Size.Width + SceneLayout.Gap;
        var grab = At("open-audio");
        window.Press(grab, ModifierKeys.None);
        window.DragTo(grab + new Vector(offset + 50, 60), ModifierKeys.Alt);
        window.Release();
        Check(w.ActiveScreen == "audio" && w.Selected.Count == 2 && group.All(key => w.OwnerOf(key)!.Key == "audio" &&
            w.RectOf(key) == By(rects[key], 50, 60)) && w.BehaviorOf("open-audio").Count > 0, "a group moves to another page with its arrangement and links");
        Check(w.Undo() && w.Document.Serialize() == before && w.ActiveScreen == "home" && w.Selected.Count == 2,
            "one undo brings the group home, still selected");
        window.Close();
    }

    static IEnumerable<System.Windows.Controls.TextBox> Boxes(DependencyObject parent)
    {
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { Visibility: not Visibility.Visible }) continue;
            if (child is System.Windows.Controls.TextBox box) yield return box;
            foreach (var inner in Boxes(child)) yield return inner;
        }
    }

    static Document ReadSample(string name) => Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", name)));

    static bool SameOrder(this Document a, Document b) => a.Serialize() == b.Serialize();

    // 05-061: a corner or a side of the common frame stretches the group
    static void CheckGroupResize(Document home)
    {
        var window = new EditorWindow();
        var w = window.Session;
        window.View = new Camera(1, 0, 0);
        w.SelectMany(["mute", "volume"]);
        string before = w.Document.Serialize();
        var (mute, volume, frame) = (w.RectOf("mute"), w.RectOf("volume"), w.SelectionBounds!.Value);
        string?[] Fields() => [.. window.InspectorPanel.Sections.Take(2).SelectMany(section => section.Rows).OfType<FieldPair>().SelectMany(pair => new string?[] { pair.LeftValue, pair.RightValue }).Take(4)];
        void Drag(Point from, Vector by, ModifierKeys keys) { window.Press(from, keys); window.DragTo(from + by, keys); }
        Point corner = new(frame.Right, frame.Bottom);

        window.Press(corner, ModifierKeys.None);
        window.Release();
        Check(!w.CanUndo && w.Selected.Count == 2, "a click on the corner of a group keeps the group and the document");
        Drag(corner, new(60, 34), ModifierKeys.None);
        Check(!w.CanUndo && window.Guides == default && Fields().SequenceEqual([$"{frame.X}", $"{frame.Y}", $"{frame.Width + 60}", $"{frame.Height + 34}"]),
            $"the card follows the frame while a corner is dragged: {string.Join(" ", Fields())}");
        window.Release();
        var larger = frame with { Width = frame.Width + 60, Height = frame.Height + 34 };
        var expected = LayerGeometry.Scale([mute, volume], larger);
        Check(w.SelectionBounds == larger && w.RectOf("mute") == expected[0] && w.RectOf("volume") == expected[1] && w.Selected.Count == 2 &&
            w.RectOf("mute").Width > mute.Width && w.RectOf("volume").X > volume.X, "a corner stretches places and sizes together");
        window.EditKey(Key.Z, ModifierKeys.Control);
        Check(!w.CanUndo && w.Document.Serialize() == before && w.Selected.Count == 2, "one undo returns the whole group");

        Drag(new(frame.Right, frame.Y + frame.Height / 2.0), new(-100, 20), ModifierKeys.Alt);
        window.Release();
        Check(w.SelectionBounds == new PixelRect(frame.X + 100, frame.Y, frame.Width - 200, frame.Height) && w.RectOf("mute").Height == mute.Height && w.Undo(),
            "a side changes one direction, with Alt from the centre");
        Drag(corner, new(-frame.Width / 4.0, 0), ModifierKeys.Shift | ModifierKeys.Alt);
        window.Release();
        var half = w.SelectionBounds!.Value;
        Check(Math.Abs((double)half.Width / half.Height - (double)frame.Width / frame.Height) < .2 && half.Width == frame.Width / 2 && w.Undo(), "Shift keeps the proportions of the group");
        Drag(corner, new(80, 80), ModifierKeys.None);
        window.EditKey(Key.Escape, ModifierKeys.None);
        Check(!window.Dragging && !w.CanUndo && w.Document.Serialize() == before, "Esc cancels the stretching");

        // The gap on the card while the corner is held and after it: Mute ends at 284, Volume starts at 330
        string? Gap() => ((FieldPair)window.InspectorPanel.Sections.First(section => section.Key == "Spacing").Rows[0]).LeftValue;
        string? started = Gap();
        Drag(corner, new(frame.Width, 0), ModifierKeys.None);
        string? held = Gap();
        window.Release();
        Check(started == "46" && held == Gap() && held == $"{w.RectOf("volume").X - w.RectOf("mute").Right}" && held != started && w.Undo(),
            $"the gap on the card changes while a corner is dragged: {started}, {held}");

        // Preview and committed canvas agree, also where a still layer lies between and one starts outside the panel
        w.SetRect("card", w.RectOf("card") with { X = -60 });
        w.SelectMany(["card", "mute"]);
        using (var preview = new CanvasRenderer.DragPreview(w, w.Selected))
        {
            preview.Rect = preview.Start with { Width = preview.Start.Width - 77, Height = preview.Start.Height + 41 };
            var committed = new EditorSession(w.Document);
            committed.SelectMany(w.Selected);
            committed.ScaleSelection(preview.Rect);
            Check(Painted(w, preview).SequenceEqual(Painted(committed, null)), "the stretched preview matches the committed canvas, stacking, frames and points included");
        }
        byte[] Painted(EditorSession session, CanvasRenderer.DragPreview? preview)
        {
            using var bitmap = new SKBitmap(1280, 800);
            using var canvas = new SKCanvas(bitmap);
            CanvasRenderer.Draw(canvas, session, new Camera(1, 0, 0), null, drag: preview);
            return bitmap.Bytes;
        }
        window.Close();
    }
}

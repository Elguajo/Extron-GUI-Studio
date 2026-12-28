using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-105, 05-117: Design with the layers in lines
internal static partial class Program
{
    static void CheckOutlineView()
    {
        var session = new EditorSession(Document.Create("landscape", "Outlines"));
        string clear = session.AddLayer("button", new(100, 100, 200, 80)), cover = session.AddLayer("shape", new(250, 60, 200, 200)), hidden = session.AddLayer("shape", new(700, 100, 80, 80));
        foreach (string state in new[] { "normal", "feedback", "pressed" })
        {
            session.EditProperty(clear, $"states.{state}.fill", "#00000000");
            session.EditProperty(clear, $"states.{state}.text", "");
        }
        session.Hide([hidden], true);
        session.Select(null);
        foreach (string round in new[] { clear, cover })
            if (session.Layer(round)!.Data["native"]?["radius"] is not null) session.EditProperty(round, "native.radius", "0");
        string before = session.Document.Serialize();
        var view = new Camera(1, 0, 0);
        SKColor[] Drawn(bool outlines, CanvasRenderer.DragPreview? drag = null, Camera? camera = null, float dpi = 1)
        {
            using var image = new SKBitmap(1280, 800);
            using (var canvas = new SKCanvas(image))
            {
                canvas.Scale(dpi);
                CanvasRenderer.Draw(canvas, session, camera ?? view, null, drag: drag, outlines: outlines ? new() : null);
            }
            return image.Pixels;
        }
        SKColor At(SKColor[] pixels, int x, int y) => pixels[y * 1280 + x];
        bool Line(SKColor[] pixels, int x, int y) => At(pixels, x, y) == Palette.NameOther;

        var usual = Drawn(false);
        var edges = Drawn(true);
        Check(At(usual, 100, 140) == Palette.Page && At(usual, 299, 140) == At(usual, 350, 140), "outline view: the usual view has no edge of a transparent button, and a shape covers its end");
        Check(new[] { (100, 140), (299, 140), (150, 100), (150, 179), (280, 100), (250, 200), (449, 200) }.All(at => Line(edges, at.Item1, at.Item2)), "outline view: every edge of both is seen, through the shape as well");
        Check(At(edges, 200, 140) == Palette.Ring && At(edges, 350, 200) == Palette.Ring && !Line(edges, 700, 140), "outline view: no fills, and a hidden layer stays hidden");
        Check(Drawn(false).SequenceEqual(usual) && session.Document.Serialize() == before, "outline view: switched off, the picture is the same as before and the project untouched");

        // Lines keep their width at any zoom, and take more pixels on a denser screen
        var far = Drawn(true, camera: new Camera(.5, 0, 0));
        Check(Line(far, 50, 70) && !Line(far, 51, 70) && Line(far, 149, 70), "outline view: one pixel at half the size");
        var dense = Drawn(true, dpi: 2);
        Check(Line(dense, 200, 280) && Line(dense, 201, 280) && !Line(dense, 202, 280), "outline view: two pixels where the screen has two for one");

        // A drag: the edge goes along, without fills and without the old place
        using (var drag = new CanvasRenderer.DragPreview(session, cover))
        {
            drag.Rect = drag.Start with { X = 500 };
            var moved = Drawn(true, drag);
            Check(Line(moved, 500, 200) && Line(moved, 699, 200) && !Line(moved, 449, 200) && Line(moved, 299, 140) && At(moved, 600, 150) == Palette.Ring, "outline view: a dragged layer moves as its edge");
        }
        using (var copies = new CanvasRenderer.DragPreview(session, cover) { Copies = true })
        {
            copies.Rect = copies.Start with { X = 500 };
            var both = Drawn(true, copies);
            Check(Line(both, 500, 200) && Line(both, 449, 200), "outline view: a dragged copy leaves the original in its place");
        }

        // Many layers use a kept picture of the page: neither view gets the other's
        var crowd = new EditorSession(Document.Create("landscape", "Crowd"));
        for (int i = 0; i < 260; i++) crowd.AddLayer("shape", new(i % 20 * 60, i / 20 * 60, 50, 50));
        crowd.Select(null);
        using (var surface = SKSurface.Create(new SKImageInfo(1280, 800)))
        {
            SKColor Middle(bool outlines)
            {
                for (int i = 0; i < 3; i++) CanvasRenderer.Draw(surface.Canvas, crowd, view, null, outlines: outlines ? new() : null);
                using var image = surface.Snapshot();
                using var pixels = SKBitmap.FromImage(image);
                return pixels.GetPixel(25, 25);
            }
            var full = Middle(false);
            Check(full != Palette.Ring && Middle(true) == Palette.Ring && Middle(false) == full, "outline view: a page kept as a picture is not shown in place of it");
            CanvasRenderer.Forget(surface);
        }

        CheckOutlineForms();
        CheckOutlinePicking();

        // In the window: a key, the menu, Design alone
        Loc.Instance.Language = "en";
        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        window.NewProject("landscape");
        var own = window.Session;
        string key = own.AddLayer("shape", new(100, 100, 300, 200));
        own.Select(null);
        window.View = view;
        SKColor Inside()
        {
            using var image = new SKBitmap(1280, 800);
            using (var canvas = new SKCanvas(image)) window.Paint(canvas);
            return image.GetPixel(250, 200);
        }
        var command = window.CommandOf("OutlineView");
        var (fill, camera, document) = (Inside(), window.View, own.Document);
        var button = (System.Windows.Controls.Primitives.ToggleButton)window.FindName("StatusOutline");
        Check(command is { Text: "Outline view", Keys: "Ctrl+Y" } && command.On!() == false && window.EditKey(Key.Y, ModifierKeys.Control) && command.On() && Inside() == Palette.Ring && fill != Palette.Ring,
            "outline view: Ctrl+Y shows the lines, as in Illustrator");
        Check(button is { IsChecked: true, IsEnabled: true } && ((System.Windows.Controls.TextBlock)window.FindName("Status")).Text == "Outline view. Ctrl+Y brings the colors back", "outline view: the status bar shows it and names the way back");
        Check(window.EditKey(Key.Y, ModifierKeys.Control, repeat: true) && window.EditKey(Key.Y, ModifierKeys.Control, repeat: true) && window.EditKey(Key.Y, ModifierKeys.Control, repeat: true) && command.On!() && Inside() == Palette.Ring,
            "outline view: a held key switches once");
        Check(window.EditKey(Key.Y, ModifierKeys.Control) && !command.On!() && button.IsChecked == false && Inside() == fill && window.View == camera && ReferenceEquals(own.Document, document), "outline view: the second Ctrl+Y brings the usual view back");
        Check(window.EditKey(Key.O, ModifierKeys.Control | ModifierKeys.Shift) && command.On!() && window.EditKey(Key.O, ModifierKeys.Control | ModifierKeys.Shift) && !command.On!() && window.EditKey(Key.Y, ModifierKeys.Control) && command.On!(), "outline view: Ctrl+Shift+O does the same, as in Figma");
        Check(ReferenceEquals(own.Document, document) && own.Undo() && window.EditKey(Key.Z, ModifierKeys.Control | ModifierKeys.Shift) && ReferenceEquals(own.Document, document), "outline view: Ctrl+Shift+Z is the redo");
        own.Select(null);

        // The options change what the mouse takes and are kept for the next time
        var (hiddenToo, bounds) = (window.CommandOf("OutlineHidden"), window.CommandOf("OutlineBounds"));
        own.Hide([key], true);
        window.Press(new(250, 200), ModifierKeys.None);
        window.Release();
        bool passed = own.Selection is null;
        Check(hiddenToo.On!() == false && hiddenToo.Run() && bounds.Run() && hiddenToo.On() && AppSettings.Load(AppSettings.DefaultPath) is { OutlineHidden: true, OutlineBounds: true }, "outline view: its options are kept");
        window.Press(new(250, 200), ModifierKeys.None);
        window.Release();
        Check(passed && own.Selection == key, "outline view: a hidden layer is taken once it is shown");
        hiddenToo.Run();
        bounds.Run();
        own.Hide([key], false);
        document = own.Document;
        own.Select(key);
        own.SetRect(key, own.RectOf(key) with { Width = 340 });
        own.SetMode(EditorMode.Logic);
        Check(!command.Can && button is { IsChecked: false, IsEnabled: false } && Inside() == fill, "outline view: Logic keeps its look, and the switch waits");
        own.SetMode(EditorMode.Design);
        own.StartTry();
        Check(!command.Can && Inside() == fill, "outline view: so does Try");
        own.StopTry();
        Check(Inside() == Palette.Ring && command.Run() && !command.On!() && Inside() == fill && window.View == camera && own.Selection == key && own.RectOf(key).Width == 340, "outline view: switched off, the look, the view and the selection are there, with the new width");
        Check(own.Undo() && own.RectOf(key).Width == 300 && ReferenceEquals(own.Document, document), "outline view: one undo takes the width back, the view itself is no step");
        own.Settle("Outlines");
        window.Close();
    }

    // The lines are the layer's form, not its place
    static void CheckOutlineForms()
    {
        var session = new EditorSession(Document.Create("landscape", "Forms"));
        string big = session.AddLayer("label", new(100, 100, 400, 120)), small = session.AddLayer("label", new(100, 300, 400, 40));
        string round = session.AddLayer("shape", new(600, 100, 200, 100)), slider = session.AddLayer("slider", new(600, 300, 300, 60)), over = session.AddLayer("shape", new(1200, 500, 200, 100));
        foreach (var (key, size) in new[] { (big, "90"), (small, "12") })
        {
            session.EditProperty(key, "text", "HHHH");
            session.EditProperty(key, "font.size", size);
        }
        session.EditProperty(over, "native.radius", "0");
        // An ellipse comes only with a file
        var file = System.Text.Json.Nodes.JsonNode.Parse(session.Document.Serialize())!;
        void Turn(System.Text.Json.Nodes.JsonNode? node)
        {
            if (node is System.Text.Json.Nodes.JsonObject item && item["key"]?.ToString() == round && item["native"] is { } native) native["shape"] = "ellipse";
            else if (node is System.Text.Json.Nodes.JsonObject parts) foreach (var part in parts) Turn(part.Value);
            else if (node is System.Text.Json.Nodes.JsonArray list) foreach (var part in list) Turn(part);
        }
        Turn(file);
        session = new EditorSession(Document.Read(file.ToJsonString()));
        session.Select(null);
        SKColor[] Drawn(OutlineLook look, double scale = 1)
        {
            using var image = new SKBitmap(1280, 800);
            using (var canvas = new SKCanvas(image)) CanvasRenderer.Draw(canvas, session, new Camera(scale, 0, 0), null, outlines: look);
            return image.Pixels;
        }
        int Dark(SKColor[] pixels, int x, int y, int width, int height) => Enumerable.Range(y, height).Sum(row => Enumerable.Range(x, width).Count(column => pixels[row * 1280 + column] != Palette.Ring));
        var plain = Drawn(new());
        // Across the first bar of the big H: a line, nothing, a line. The small letters have no gap inside
        bool[] across = [.. Enumerable.Range(100, 40).Select(x => plain[140 * 1280 + x] != Palette.Ring)];
        int left = Array.IndexOf(across, true);
        Check(left >= 0 && across.Skip(left).Take(20).Contains(false) && Dark(plain, 100, 300, 60, 40) > 60, "outline view: a text is its letters' contours, a small one is filled");
        Check(Dark(plain, 480, 100, 20, 120) == 0 && Dark(plain, 600, 100, 8, 8) == 0 && Dark(plain, 600, 150, 4, 4) > 0 && Dark(plain, 600, 300, 300, 4) == 0 && Dark(plain, 640, 310, 200, 40) > 300, "outline view: a label has no box, an ellipse is one, a slider is its track and thumb");
        var bounds = Drawn(new(Bounds: true));
        Check(Dark(bounds, 480, 100, 20, 120) > 100 && Dark(bounds, 600, 100, 8, 8) == 15 && Dark(bounds, 600, 300, 300, 1) == 300, "outline view: the bounds show the place of all three");
        // Out of the page
        Check(Dark(plain, 1200, 520, 1, 60) == 60 && Drawn(new(), .5)[275 * 1280 + 699] == Palette.NameOther, "outline view: a layer is not cut at the page's edge");
        session.Hide([over], true);
        int Shown(OutlineLook look) => Enumerable.Range(510, 80).Count(y => Drawn(look)[y * 1280 + 1200] == Palette.NameOther);
        Check(Shown(new()) == 0 && Shown(new(Hidden: true)) is > 20 and < 70, "outline view: a hidden layer is dashed, and only when asked for");
    }

    // A click takes what its line shows
    static void CheckOutlinePicking()
    {
        var session = new EditorSession(Document.Create("landscape", "Picking"));
        string under = session.AddLayer("button", new(200, 200, 100, 60)), cover = session.AddLayer("shape", new(100, 100, 400, 300)), over = session.AddLayer("shape", new(1200, 500, 200, 100));
        session.EditProperty(cover, "native.radius", "0");
        session.EditProperty(over, "native.radius", "0");
        session.Select(null);
        string before = session.Document.Serialize();
        var view = new Camera(1, 0, 0);
        OutlineLook look = new();
        string? At(double x, double y, OutlineLook? outlines, Camera? camera = null) => CanvasInput.Hover(session, camera ?? view, x, y, outlines).Layer;
        Check(At(250, 230, null) == cover && At(250, 230, look) == under && At(150, 130, look) == cover, "outline picking: a button under a larger shape is taken inside, beside it the shape");
        Check(At(200, 230, look) == under && At(103, 230, look) == cover && At(97, 230, look) == cover && At(90, 230, look) is null, "outline picking: a line is taken from both sides");
        Check(At(1390, 550, null) is null && At(1390, 550, look) == over && At(48.5, 80, look, new Camera(.5, 0, 0)) == cover, "outline picking: outside the page too, and as near at any zoom");
        CanvasInput.Press(session, view, ToolChoice.Move, 250, 230, false, false, outlines: look).Tool?.Dispose();
        Check(session.Selection == under && session.Document.Serialize() == before, "outline picking: a press selects the covered button");
        session.Select(null);
        // Lines that cross: the nearest one
        session.SetRect(under, new(450, 200, 100, 60));
        Check(At(499, 230, look) == cover && At(530, 201, look) == under, "outline picking: where two overlap the nearest line decides");
        session.SetRect(under, new(200, 200, 100, 60));
        session.Hide([under], true);
        Check(At(250, 230, look) == cover && At(250, 230, new(Hidden: true)) == under, "outline picking: a hidden one only while it is shown");
        IReadOnlyList<string> Framed(OutlineLook? outlines)
        {
            session.Select(null);
            using var frame = CanvasInput.Press(session, view, ToolChoice.Move, 600, 450, false, false, outlines: outlines).Tool!;
            frame.Update(view, 50, 50, false, false);
            return ((MarqueeTool)frame).Keys;
        }
        Check(Framed(look).SequenceEqual([cover]) && Framed(new(Hidden: true)).SequenceEqual([under, cover]), "outline picking: so does the selection frame");
        session.Hide([under], false);
        session.Lock([under], true);
        Check(At(250, 230, look) == cover, "outline picking: a locked one is passed over, as usual");
        session.Lock([under], false);
        session.SetMode(EditorMode.Logic);
        Check(At(250, 230, look) == At(250, 230, null), "outline picking: Logic picks as usual");
    }
}

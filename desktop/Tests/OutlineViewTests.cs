using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// 05-105: Design with the edges of the layers alone
internal static partial class Program
{
    static void CheckOutlineView()
    {
        var session = new EditorSession(Document.Create("landscape", "Outlines"));
        string clear = session.AddLayer("button", new(100, 100, 200, 80)), cover = session.AddLayer("shape", new(250, 60, 200, 200)), hidden = session.AddLayer("shape", new(700, 100, 80, 80));
        foreach (string state in new[] { "normal", "feedback", "pressed" }) session.EditProperty(clear, $"states.{state}.fill", "#00000000");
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
                CanvasRenderer.Draw(canvas, session, camera ?? view, null, drag: drag, outlines: outlines);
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
                for (int i = 0; i < 3; i++) CanvasRenderer.Draw(surface.Canvas, crowd, view, null, outlines: outlines);
                using var image = surface.Snapshot();
                using var pixels = SKBitmap.FromImage(image);
                return pixels.GetPixel(25, 25);
            }
            var full = Middle(false);
            Check(full != Palette.Ring && Middle(true) == Palette.Ring && Middle(false) == full, "outline view: a page kept as a picture is not shown in place of it");
            CanvasRenderer.Forget(surface);
        }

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
        Check(command is { Text: "Outline view", Keys: "Ctrl+Shift+O" } && command.On!() == false && window.EditKey(Key.O, ModifierKeys.Control | ModifierKeys.Shift) && command.On() && Inside() == Palette.Ring && fill != Palette.Ring,
            "outline view: Ctrl+Shift+O shows the edges");
        own.Select(key);
        own.SetRect(key, own.RectOf(key) with { Width = 340 });
        own.SetMode(EditorMode.Logic);
        Check(!command.Can && Inside() == fill, "outline view: Logic keeps its look, and the switch waits");
        own.SetMode(EditorMode.Design);
        own.StartTry();
        Check(!command.Can && Inside() == fill, "outline view: so does Try");
        own.StopTry();
        Check(Inside() == Palette.Ring && command.Run() && !command.On!() && Inside() == fill && window.View == camera && own.Selection == key && own.RectOf(key).Width == 340, "outline view: switched off, the look, the view and the selection are there, with the new width");
        Check(own.Undo() && own.RectOf(key).Width == 300 && ReferenceEquals(own.Document, document), "outline view: one undo takes the width back, the view itself is no step");
        own.Settle("Outlines");
        window.Close();
    }
}

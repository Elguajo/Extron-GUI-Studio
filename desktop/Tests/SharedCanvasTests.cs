using System.IO;
using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

internal static partial class Program
{
    // The marks of equal gaps while a layer is dragged: a line across each gap, a tick at both ends and the number on red
    static void CheckGapMarks(ScreenView screen)
    {
        using var image = new SKBitmap(400, 300);
        using var canvas = new SKCanvas(image);
        bool Red(int x, int y) => image.GetPixel(x, y) is { Red: > 110, Green: < 160 };
        void Draw(double scale, SnapGuides guides)
        {
            canvas.Clear(SKColors.Black);
            guides.Draw(canvas, new Camera(scale, 10, 20), new Placed(screen, 0, 0));
        }
        bool Empty() => image.Pixels.All(pixel => pixel == SKColors.Black);

        foreach (int scale in new[] { 1, 2 })
        {
            int At(int x) => 10 + x * scale;
            int y = 20 + 60 * scale;
            Draw(scale, new(null, null, Horizontal: new(20, 100, 40, 60)));
            Check(new[] { 20, 100 }.All(start => Red(At(start) + 2, y) && Red(At(start + 40) - 2, y) && !Red(At(start) - 3, y) && !Red(At(start + 40) + 3, y)) && !Red(At(80), y),
                $"horizontal gap marks at {scale}x: two lines from edge to edge, nothing between them");
            Check(new[] { 20, 60, 100, 140 }.All(edge => Red(At(edge), y - 3) && Red(At(edge), y + 3) && !Red(At(edge), y - 6) && !Red(At(edge), y + 6)),
                $"horizontal gap marks at {scale}x: a tick of 4 px at every edge, whatever the zoom");
            Check(new[] { 40, 120 }.All(middle => Red(At(middle) - 8, y - 14) && Red(At(middle) + 8, y - 14)), $"horizontal gap marks at {scale}x: the number stands above the middle");

            int x = 10 + 60 * scale;
            int Down(int at) => 20 + at * scale;
            Draw(scale, new(null, null, Vertical: new(10, 80, 40, 60)));
            Check(new[] { 10, 80 }.All(start => Red(x, Down(start) + 2) && Red(x, Down(start + 40) - 2) && !Red(x, Down(start) - 3) && !Red(x, Down(start + 40) + 3)) && !Red(x, Down(65)),
                $"vertical gap marks at {scale}x: two lines from edge to edge, nothing between them");
            Check(new[] { 10, 50, 80, 120 }.All(edge => Red(x - 3, Down(edge)) && Red(x + 3, Down(edge)) && !Red(x - 6, Down(edge)) && !Red(x + 6, Down(edge))),
                $"vertical gap marks at {scale}x: a tick of 4 px at every edge, whatever the zoom");
            Check(new[] { 30, 100 }.All(middle => Red(x + 11, Down(middle)) && Red(x + 27, Down(middle))), $"vertical gap marks at {scale}x: the number stands beside the middle");
        }
        Draw(1, default);
        Check(Empty(), "no gap: nothing is drawn");
    }

    static void CheckSharedCanvas()
    {
        var layout = new EditorSession(Document.Create("landscape", "Spacing"));
        layout.AddLayer("button", new(100, 150, 80, 40));
        layout.AddLayer("button", new(200, 150, 80, 40));
        var start = new PixelRect(400, 350, 80, 40);
        var key = layout.AddLayer("button", start);
        layout.Select(key);
        var view = new Camera(1, 0, 0);
        string beforeHover = layout.Document.Serialize();
        using (var pixels = new SKBitmap(600, 500))
        using (var surface = new SKCanvas(pixels))
        {
            foreach (int x in new[] { 400, 480 })
            foreach (int y in new[] { 350, 390 })
            {
                int outside = x == 400 ? -1 : 1;
                Check(FramePoints.Near(layout, view, x + outside * 23, y) &&
                    !FramePoints.Near(layout, view, x + outside * 24, y) &&
                    !FramePoints.Near(layout, view, x + outside * 20, y + (y == 350 ? -15 : 15)),
                    $"corner {x},{y}: hover uses a strict 24 pixel radius");
                CanvasRenderer.Draw(surface, layout, view, null);
                int sample = x + (outside < 0 ? -8 : 7);
                var idle = pixels.GetPixel(sample, y);
                CanvasRenderer.Draw(surface, layout, view, null, pointer: new SKPoint(x, y));
                Check(pixels.GetPixel(sample, y) != idle, $"corner {x},{y}: hover grows the painted handle");
            }
        }
        Check(layout.Document.Serialize() == beforeHover, "hovering selection corners leaves the document intact");
        CheckMoveResizeTool(layout, key, start);
        (PixelRect Rect, SnapGuides Guides) Snap(double x, double y, double scale = 1, bool shift = false, bool alt = false) =>
            Snapping.Apply(start, Grip.None, x - start.X, y - start.Y, scale, layout.Screens[0], layout.Size, [key], shift, alt);
        foreach (double scale in new[] { .5, 1, 2 })
        {
            // Approach from the left. At 50% an approach from the right can snap to the next button instead.
            var edge = Snap(100 - 6 / scale, 300, scale);
            var beyond = Snap(100 - 6 / scale - 1, 300, scale);
            Check(edge.Rect.X == 100 && edge.Guides.X == 100 && beyond.Guides.X == null &&
                beyond.Rect.X == 100 - 6 / scale - 1, $"snap radius is six view pixels at {scale:P0}");
        }
        Check(Snap(103, 151, alt: true) == (new PixelRect(103, 151, 80, 40), default(SnapGuides)),
            "Alt disables alignment and removes guides");
        Check(Snap(603, 377).Rect == new PixelRect(600, 380, 80, 40), "both panel centre lines align");
        Check(Snap(103, 151, shift: true).Rect == new PixelRect(100, 350, 80, 40), "Shift preserves the locked axis");
        var spaced = Snap(303, 152);
        Check(spaced.Rect == new PixelRect(300, 150, 80, 40) && spaced.Guides.Horizontal?.Length == 20,
            "third button repeats the 20 px gap while aligned on the row");
        // A layer between two pixels: sides meet there, but no centre pulls a layer off the whole pixels
        var apart = new EditorSession(Document.Create("landscape", "Fractions"));
        string other = apart.AddLayer("button", new PixelRect(100.5, 300, 81, 40)), held = apart.AddLayer("button", new PixelRect(500, 600, 80, 40));
        PixelRect Beside(double x) => Snapping.Apply(apart.RectOf(held), Grip.None, x - 500, -300, 1, apart.Screens[0], apart.Size, [held], false, false).Rect;
        Check(other != held && Beside(99).X == 100.5 && Beside(103).X == 101.5 && Beside(184).X == 181.5 && Beside(120).X == 120, "a layer between two pixels: sides snap to it exactly, everything else lands on whole pixels");
        var ratio = Snapping.Apply(start, Grip.Right | Grip.Bottom, 157, 80, 1, layout.Screens[0], layout.Size, [key], true, false);
        Check(ratio.Rect.Right == 640 && ratio.Rect.Width == ratio.Rect.Height * 2, "Shift resize snaps and keeps the ratio");
        using (var preview = new CanvasRenderer.DragPreview(layout, key) { Guides = new(100, null) })
        using (var image = new SKBitmap(1280, 800))
        using (var canvas = new SKCanvas(image))
        {
            CanvasRenderer.Draw(canvas, layout, new(1, 0, 0), null, drag: preview);
            var pixel = image.GetPixel(100, 80);
            Check(pixel.Red > pixel.Green && pixel.Red > pixel.Blue, "a red guide is painted at the aligned X");

            // At 150% DPI the half-scale page occupies (150,120)..(1110,720) in device pixels.
            canvas.Scale(1.5f);
            var camera = new Camera(.5, 100, 80);
            preview.Guides = new(100, 200);
            CanvasRenderer.Draw(canvas, layout, camera, null, drag: preview);
            bool Red(int x, int y) => image.GetPixel(x, y) is { Red: > 110, Green: < 100 };
            Check(Red(225, 0) && Red(225, 799) && Red(0, 270) && Red(1279, 270),
                "alignment guides reach all four viewport edges beyond the page at 150% DPI");
            CanvasRenderer.Draw(canvas, layout, camera, null);
            Check(!Red(225, 0) && !Red(1279, 270), "finishing a drag clears guides outside the page");
        }

        CheckGapMarks(layout.Screens[0]);

        // What the builds that moved and folded every card may have left in the settings
        string[] fixedBars = ["LeftPanel", "RightPanel", "ToolBar", "ZoomBar"];
        foreach (string name in fixedBars) AppSettings.Current.Panels[name] = new(Folded: name.EndsWith("Bar"), X: .5, Y: .5);
        AppSettings.Current.Panels["Bar"] = new(Folded: true);
        var window = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json"));
        var session = window.Session;
        var pages = SceneLayout.Place(session);
        var cam = window.View = new Camera(1, 0, 0);
        int offset = session.Size.Width + SceneLayout.Gap;
        CheckSelectionTool(new EditorSession(session.Document), offset);
        Check(pages.Count == 3 && SceneLayout.Hit(session, cam, offset + 110, 100) is { Screen.Key: "audio", X: 110 },
            "Design hit test on the second page uses local coordinates");
        session.SetMode(EditorMode.Logic);
        Check(SceneLayout.Place(session).SequenceEqual(pages), "Logic and Design share screen positions");
        session.SetMode(EditorMode.Design);
        session.Select("open-audio");
        var before = session.Document.Serialize();
        window.StartDrag("open-audio", Grip.None, new Point(130, 230));
        window.DragTo(new Point(1330, 230), ModifierKeys.None);
        window.EndDrag();
        Check(!session.CanUndo && session.Document.Serialize() == before, "release in the gap cancels the move");
        window.StartDrag("open-audio", Grip.None, new Point(130, 230));
        window.DragTo(new Point(offset + 320, 300), ModifierKeys.Alt);
        window.EndDrag();
        Check(session.ActiveScreen == "audio" && session.RectOf("open-audio") == new PixelRect(302, 288, 172, 66) &&
            session.BehaviorOf("open-audio").Count > 0 && session.Layer("open-audio")!.Data.Id("objectId") == 101,
            "moving to another page preserves identity, links and pointer offset");
        Check(session.Undo() && !session.CanUndo && session.ActiveScreen == "home" && session.Document.Serialize() == before,
            "one undo restores screen, order and geometry");
        session.Select("open-audio");
        window.StartDrag("open-audio", Grip.None, new Point(130, 230));
        window.DragTo(new Point(180, 270), ModifierKeys.Alt);
        session.StartTry();
        Check(!window.Dragging && session.Document.Serialize() == before && session.CanRedo,
            "entering Try cancels the pending window gesture without rewriting history");
        Check(SceneLayout.Place(session).Count == 1 && !session.CanEdit, "Try isolates the running page");
        session.StopTry();
        var panel = (Card)window.FindName("LeftPanel");
        var group = (System.Windows.Controls.DockPanel)panel.Child;
        var header = (System.Windows.Controls.DockPanel)group.Children[0];
        var toggle = (System.Windows.Controls.Button)header.Children[0];
        var icon = (System.Windows.Shapes.Path)toggle.Content;
        bool Says(string key) => ((string)toggle.ToolTip).StartsWith(Loc.T(key), StringComparison.Ordinal) &&
            System.Windows.Automation.AutomationProperties.GetName(toggle) == (string)toggle.ToolTip;
        bool offered = Says("FoldBar");
        toggle.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        Check(offered && icon.Visibility == Visibility.Visible && Says("ExpandBar"), "folded panel keeps its icon, the button offers to expand it");
        window.MoveBar(300, 450);
        AppSettings.Current.Save();
        var stored = AppSettings.Load(AppSettings.DefaultPath);
        Check(group.Children[1].Visibility == Visibility.Collapsed &&
            stored.Panels["LeftPanel"] is { Folded: true, X: null, Y: null } &&
            stored.Panels["Bar"] is { Folded: false, X: >= 0 and <= 1, Y: >= 0 and <= 1 },
            "folding a panel and moving the modes persist, the coordinates bounded and only for the modes");
        var modes = (System.Windows.Controls.DockPanel)((Card)window.FindName("Bar")).Child;
        Check(((System.Windows.Controls.DockPanel)modes.Children[0]).Children is [System.Windows.Controls.Primitives.Thumb] &&
            modes.Children[1].Visibility == Visibility.Visible,
            "Bar has no fold button and opens expanded from settings that folded it");
        foreach (string name in fixedBars[..2])
        {
            var side = (Card)window.FindName(name);
            Check(side.Flat && side.RenderTransform.Value.IsIdentity, name + " stays docked whatever place older settings hold");
        }
        CheckFixedBars(window, fixedBars[2..3]);  // the zoom is in the status bar since 05-016
        window.ResetBars();
        Check(icon.Visibility == Visibility.Visible && Says("FoldBar"), "expanded panel offers to collapse it");
        Check(group.Children[1].Visibility == Visibility.Visible && AppSettings.Load(AppSettings.DefaultPath).Panels.Count == 0 &&
            session.Document.Serialize() == before, "reset restores expanded panels without touching the project");
        window.Close();
    }

    // The tools have no grip and stay at their edge whatever the settings hold
    private static void CheckFixedBars(EditorWindow window, string[] names)
    {
        foreach (string name in names)
        {
            var card = (Card)window.FindName(name);
            bool grip = card.Child is System.Windows.Controls.DockPanel { Children: [System.Windows.Controls.DockPanel header, ..] } &&
                header.Children.OfType<System.Windows.Controls.Primitives.Thumb>().Any();
            Check(!grip && card.RenderTransform.Value.IsIdentity && card.Child.Visibility == Visibility.Visible,
                name + " cannot be dragged and ignores a saved place");
        }
    }
}

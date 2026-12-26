using System.IO;
using System.Windows;
using System.Windows.Input;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Windows;
using SkiaSharp;

internal static partial class Program
{
    static void CheckSharedCanvas()
    {
        var layout = new EditorSession(StudioDocument.Create("tlp-pro-1025m", "Spacing"));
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

        // What the builds that moved and folded every card may have left in the settings
        string[] fixedBars = ["LeftPanel", "RightPanel", "ToolBar", "ZoomBar"];
        foreach (string name in fixedBars) AppSettings.Current.Panels[name] = new(Folded: name.EndsWith("Bar"), X: .5, Y: .5);
        AppSettings.Current.Panels["Bar"] = new(Folded: true);
        var window = new EditorWindow(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json"));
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
            session.BehaviorOf("open-audio").Count > 0 && (int)session.Layer("open-audio")!.Data["objectId"]! == 101,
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

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-015: the side panels dock at an edge, come off it and float, as Illustrator's
internal static partial class Program
{
    static void CheckSidePanels()
    {
        // The rule alone
        Check(SideDock.Zone(24, 1000, 0, 0) == DockSide.Left && SideDock.Zone(25, 1000, 0, 0) is null &&
            SideDock.Zone(976, 1000, 0, 0) == DockSide.Right, "side dock: 24 px from an edge");
        Check(SideDock.Zone(270, 1000, 256, 0) == DockSide.Left && SideDock.Zone(290, 1000, 256, 0) is null, "side dock: beside a panel that is there");
        Check(SideDock.Keep(5000, 5000, 256, 1000, 700) == (736, 572) && SideDock.Keep(-50, -50, 256, 1000, 700) == (8, 8) && SideDock.Height(572, 700) == 120,
            "side dock: a floating panel stays in the workspace");

        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.Toolbar = null;
        saved.Language = "en";
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.UpdateLayout();
        T Part<T>(string name) => (T)window.FindName(name);
        Card left = Part<Card>("LeftPanel"), right = Part<Card>("RightPanel"), arrange = Part<Card>("ArrangeBar");
        var space = Part<Grid>("Workspace");
        var zone = space.Children.OfType<Border>().First(part => System.Windows.Automation.AutomationProperties.GetAutomationId(part) == "DockZone");
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        Rect At(FrameworkElement card) { Settle(); return new(card.TranslatePoint(new Point(), space), card.RenderSize); }
        Point Head(Card card) { var at = At(card); return new(at.X + at.Width / 2, at.Y + 12); }
        void Drag(Card card, Point to) { window.StartSide(card.Name, Head(card)); window.DragSide(to); Settle(); }
        double wide = space.ActualWidth, tall = space.ActualHeight;
        var strip = Part<Border>("ControlStrip");
        double above = strip.ActualHeight;
        Rect Column(double x, double width) => new(x, -above, width, tall + above);  // from the top bar down, past the Control Panel
        string untouched = window.Session.Document.Serialize();

        // Docked: flush with the edge, the whole height
        Check(At(left) == Column(0, 256) && At(right) == Column(wide - 276, 276) && left.Flat && right.Flat, "side panels: docked at both edges, the whole height");
        Check(above > 40 && At(strip) == new Rect(256, -above, wide - 256 - 276, above) && At(arrange) == new Rect(256, 0, 43, tall), "side panels: the Control Panel stands between them, the arrange panel under it");
        var surface = Part<FrameworkElement>("Surface");
        var focus = new FocusLine(surface);
        System.Windows.Documents.AdornerLayer.GetAdornerLayer(surface)!.Add(focus);
        Settle();
        Check(At(focus.Line) == new Rect(1 + 256 + 43, 1, wide - 256 - 43 - 276 - 2, tall - 2), $"side panels: the canvas' focus line does not cross them ({At(focus.Line)})");
        window.CommandOf("ControlBar").Run();
        Settle();
        Check(!strip.IsVisible && At(left).Y == 0 && At(left).Height == space.ActualHeight && space.ActualHeight == tall + above, "side panels: without the Control Panel they stay as high");
        window.CommandOf("ControlBar").Run();
        Settle();
        Check(At(left) == Column(0, 256) && At(strip).Width == wide - 532, "side panels: and with it again");

        // 05-043: the left panel is the screens and the layers alone; the project's name is in the tip of Saved. 05-044: the
        // right one is the properties alone. In Try neither has anything to show, the Control Panel takes the whole width
        FrameworkElement screens = Part<DockPanel>("ScreensPanel"), layers = Part<DockPanel>("LayersPanel");
        double under = At(screens).Y - At(left).Y;
        Check(window.FindName("ProjectName") is null && under is >= 24 and < 40, $"left panel: the screens stand right under its head ({under})");
        Check(((string)Part<Button>("StatusSave").ToolTip).EndsWith("Project: " + window.Session.Document.Name, StringComparison.Ordinal), "status bar: the tip of Saved names the project");
        var props = Part<Border>("Props");
        Check(window.FindName("ExportButton") is null && At(props).Y - At(right).Y is >= 24 and < 30 && props.IsVisible, "right panel: the properties stand right under its head");
        var (screensAt, layersAt) = (At(screens), At(layers));
        window.Session.StartTry();
        Settle();
        Check(At(focus.Line) == new Rect(1, 1, wide - 2, tall - 2), "side panels: in Try the line goes around the whole canvas");
        bool bare = !left.IsVisible && !right.IsVisible && At(strip) is { X: 0 } running && running.Width == wide;
        window.Session.StopTry();
        System.Windows.Documents.AdornerLayer.GetAdornerLayer(surface)!.Remove(focus);
        Settle();
        Check(bare && left.IsVisible && right.IsVisible && At(strip).X == 256 && At(strip).Width == wide - 532 && At(screens) == screensAt && At(layers) == layersAt, "side panels: away in Try, then the lists stand where they were");
        // Asked as Windows does: the caption would drag the window
        var source = (System.Windows.Interop.HwndSource)PresentationSource.FromVisual(window)!;
        int Hit(Card card, double y)
        {
            var point = card.PointToScreen(new Point(80, y));
            return (int)SendMessage(source.Handle, 0x84, 0, ((int)point.Y << 16) | ((int)point.X & 0xffff));
        }
        Check(Hit(left, 1) == 1 && Hit(right, 1) == 1 && Hit(left, 12) == 1, "side panels: the head's first points belong to the panel, not to the window's caption");
        double before = window.View.X, scale = window.View.Scale;

        // Off
        var head = Head(left);
        window.StartSide("LeftPanel", head);
        window.DragSide(new(head.X + 1, head.Y));
        window.EndSide();
        Check(left.Flat && !saved.Panels.ContainsKey("LeftPanel"), "side panels: a click on the head does not take the panel off");
        Drag(left, new(500, 200));
        Check(!left.Flat && !zone.IsVisible && At(left) is { X: 372, Y: 188, Width: 256 } && At(arrange).X == 0, "side panels: dragged by the head it floats under the mouse, the arrange panel goes to the edge");
        Check(At(strip) is { X: 0 } wider && wider.Width == wide - 276, "side panels: the Control Panel takes the place of the one taken off");
        window.DragSide(new(500, 12 - above));
        Check(At(left).Contains(new Point(500, 12 - above)), "side panels: beside the Control Panel it is still under the mouse");
        window.DragSide(new(500, 200));
        window.EndSide();
        Check(At(left).X == 372 && window.View.Scale > scale - 1e-9 && Math.Abs(window.View.X - before) > 1, "side panels: the field takes the room left");
        Check(AppSettings.Load(AppSettings.DefaultPath).Panels["LeftPanel"] is { Floating: true, X: 372, Y: 188 }, "side panels: the place is saved");
        Drag(left, new(600, 99999));
        window.EndSide();
        Check(At(left) is var kept && kept.Bottom <= tall && !left.Flat && saved.Panels["LeftPanel"].Y == kept.Y, "side panels: it cannot leave the window");

        // The zone; no key takes part in the drag
        Drag(left, new(wide / 2, 200));
        window.EndSide();
        var free = At(left);
        Drag(left, new(10, 200));
        Check(zone.IsVisible && At(zone) == Column(0, 256), "side panels: near the edge the zone shows the place");
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Settle();
        Check(zone.IsVisible && !left.Flat, "side panels: Esc does nothing while the panel is dragged");
        window.EndSide(cancel: true);
        Check(At(left) == free && !left.Flat && !zone.IsVisible, "side panels: the mouse taken away puts the panel back");
        Drag(left, new(10, 200));
        window.EndSide();
        Check(At(left) == Column(0, 256) && left.Flat && At(arrange).X == 256 && Math.Abs(window.View.X - before) < 0.01, "side panels: let go there it is docked, everything as it was");

        // The other side
        Drag(left, new(wide - 290, 200));
        Check(zone.IsVisible && At(zone).Right == wide - 276, "side panels: the zone beside the other panel");
        window.EndSide();
        Check(At(left) == Column(wide - 532, 256) && At(right).Right == wide && At(strip) is { X: 0 } moved && moved.Width == wide - 532, "side panels: both at the right");
        window.DetachSide("RightPanel", false, DockSide.Left);
        window.DetachSide("LeftPanel", false, DockSide.Left);
        Check(At(left).X == 0 && At(right).X == 256 && At(arrange).X == 532, "side panels: both at the left, the arrange panel beside them");
        window.ResetBars();
        Check(At(left).X == 0 && At(right).Right == wide && saved.Panels.Count == 0, "side panels: reset docks them at their own sides");

        // Folding, docked and floating
        var fold = (Button)((DockPanel)((DockPanel)left.Child).Children[0]).Children[0];
        // 05-048: it belongs to the window's own buttons: their style untouched, the picture of the same command in the menu Panels
        Button Toggle(Card card) => (Button)((DockPanel)((DockPanel)card.Child).Children[0]).Children[0];
        Check(new[] { (Card: left, Icon: "IconLayersBar"), (Card: right, Icon: "IconInspectorBar") }.All(side => Toggle(side.Card) is { Content: System.Windows.Shapes.Path icon } button &&
            button.Style == window.FindResource("Flat") && button.Background == System.Windows.Media.Brushes.Transparent && button.Foreground == window.FindResource("Dim") &&
            icon.Data == window.FindResource(side.Icon) && icon.Stroke == button.Foreground && icon.Style == window.FindResource("Icon")), "side panels: the fold buttons look as the top bar's");
        void Click() { fold.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }
        Click();
        Check(At(left) == Column(0, 36) && At(strip).X == 36, "side panels: docked, it folds to a narrow column");
        window.StartSide("LeftPanel", new(18, 400));
        window.DragSide(new(500, 400));
        Check(At(left) is { Height: < 60 } small && small.Contains(new Point(500, 400)), "side panels: the column pulled by its middle comes off under the mouse");
        window.EndSide(cancel: true);
        Check(At(left) == Column(0, 36), "side panels: and goes back folded");
        Click();
        window.CommandOf("DetachLayers").Run();
        var place = At(left);
        Check(window.CommandOf("DetachLayers").On!() && !left.Flat && place.Y == 24 && place.X >= At(arrange).Right, "side panels: the command takes the panel off, clear of the arrange panel");
        Click();
        Check(At(left) is { Height: < 60 } head2 && head2.TopLeft == place.TopLeft, "side panels: floating, it folds to its head where it stands");
        Click();
        Check(At(left) == place, "side panels: and opens there");

        // The menu of the head
        var menu = window.SideMenu("LeftPanel");
        Check(string.Join(" | ", menu.Items.Cast<MenuItem>().Select(item => $"{item.Header}{(item.IsEnabled ? "" : " -")}")) == "Detach - | Dock left | Dock right | Collapse", "side panels: the head's menu");

        // Try, the canvas alone, another start
        window.CommandOf("DetachInspector").Run();
        Settle();
        window.CommandOf("TryCommand").Run();
        Settle();
        Check(!left.IsVisible && !right.IsVisible, "side panels: floating ones do not cover the running page");
        window.CommandOf("TryCommand").Run();
        Check(At(left) == place && right.IsVisible, "side panels: after Try they are back");
        window.CommandOf("CanvasOnly").Run();
        Check(!left.IsVisible && !right.IsVisible, "side panels: the canvas alone hides them too");
        window.CommandOf("CanvasOnly").Run();
        Check(At(left) == place, "side panels: and brings them back");
        Check(window.Session.Document.Serialize() == untouched && !window.Session.CanUndo, "side panels: the project is not touched");
        window.Close();
        saved.Panels["LeftPanel"] = AppSettings.Load(AppSettings.DefaultPath).Panels["LeftPanel"];
        window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.UpdateLayout();
        space = (Grid)window.FindName("Workspace");
        Check(At((Card)window.FindName("LeftPanel")) == place, "side panels: the next start opens it there");
        window.ResetBars();
        window.Close();
    }

    // The focus line where WPF draws it: in the layer above the window's content. The keyboard focus itself needs an active window.
    private sealed class FocusLine : System.Windows.Documents.Adorner
    {
        private readonly Control line;
        public FocusLine(FrameworkElement over) : base(over) => AddVisualChild(line = new Control { Style = over.FocusVisualStyle, IsHitTestVisible = false });
        public FrameworkElement Line => (FrameworkElement)System.Windows.Media.VisualTreeHelper.GetChild(line, 0);
        protected override int VisualChildrenCount => line is null ? 0 : 1;
        protected override System.Windows.Media.Visual GetVisualChild(int index) => line;
        protected override Size MeasureOverride(Size size) { line.Measure(AdornedElement.RenderSize); return AdornedElement.RenderSize; }
        protected override Size ArrangeOverride(Size size) { line.Arrange(new Rect(size)); return size; }
    }
}

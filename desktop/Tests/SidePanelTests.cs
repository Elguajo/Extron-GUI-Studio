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
        saved.HiddenTools.Clear();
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
        string untouched = window.Session.Document.Serialize();

        // Docked: flush with the edge, the whole height
        Check(At(left) == new Rect(0, 0, 256, tall) && At(right) == new Rect(wide - 276, 0, 276, tall) && left.Flat && right.Flat, "side panels: docked at both edges, the whole height");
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
        Check(!left.Flat && !zone.IsVisible && At(left) is { X: 372, Y: 188, Width: 256 } && At(arrange).X == 12, "side panels: dragged by the head it floats under the mouse, the arrange panel goes to the edge");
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
        Check(zone.IsVisible && At(zone) == new Rect(0, 0, 256, tall), "side panels: near the edge the zone shows the place");
        window.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Settle();
        Check(zone.IsVisible && !left.Flat, "side panels: Esc does nothing while the panel is dragged");
        window.EndSide(cancel: true);
        Check(At(left) == free && !left.Flat && !zone.IsVisible, "side panels: the mouse taken away puts the panel back");
        Drag(left, new(10, 200));
        window.EndSide();
        Check(At(left) == new Rect(0, 0, 256, tall) && left.Flat && Math.Abs(At(arrange).X - 264) < 1 && Math.Abs(window.View.X - before) < 0.01, "side panels: let go there it is docked, everything as it was");

        // The other side
        Drag(left, new(wide - 290, 200));
        Check(zone.IsVisible && At(zone).Right == wide - 276, "side panels: the zone beside the other panel");
        window.EndSide();
        Check(At(left) == new Rect(wide - 276 - 256, 0, 256, tall) && At(right).Right == wide, "side panels: both at the right");
        window.DetachSide("RightPanel", false, DockSide.Left);
        window.DetachSide("LeftPanel", false, DockSide.Left);
        Check(At(left).X == 0 && At(right).X == 256 && Math.Abs(At(arrange).X - 540) < 1, "side panels: both at the left, the arrange panel beside them");
        window.ResetBars();
        Check(At(left).X == 0 && At(right).Right == wide && saved.Panels.Count == 0, "side panels: reset docks them at their own sides");

        // Folding, docked and floating
        var fold = (Button)((DockPanel)((DockPanel)left.Child).Children[0]).Children[0];
        void Click() { fold.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle(); }
        Click();
        Check(At(left) == new Rect(0, 0, 36, tall), "side panels: docked, it folds to a narrow column");
        window.StartSide("LeftPanel", new(18, 400));
        window.DragSide(new(500, 400));
        Check(At(left) is { Height: < 60 } small && small.Contains(new Point(500, 400)), "side panels: the column pulled by its middle comes off under the mouse");
        window.EndSide(cancel: true);
        Check(At(left) == new Rect(0, 0, 36, tall), "side panels: and goes back folded");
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
}

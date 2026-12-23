using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The side panels dock and come off as Illustrator's (05-015): dragged by the head a panel floats over the canvas, near
// an edge a blue zone shows where it will stand. A double click folds it. Docked
// it is flush with the edge and takes its width from the field.
public partial class EditorWindow
{
    private const double Strip = 36, FloatHeight = 560;
    private sealed record SideDrag(Card Card, PanelLayout Before, Point From, Point Offset)
    {
        public bool Moved { get; set; }
        public DockSide? Zone { get; set; }
    }
    private SideDrag? sideDrag;
    private readonly Border dockZone = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed };

    private IEnumerable<Card> SidePanels => [LeftPanel, RightPanel];
    private static DockSide Home(Card card) => card.Name == "LeftPanel" ? DockSide.Left : DockSide.Right;
    private DockSide SideOf(Card card) => LayoutOf(card).Side ?? Home(card);
    private bool Floating(Card card) => LayoutOf(card).Floating;
    private bool Trying => session?.Trying == true;
    private double SideWidth(Card card) => Folded(card) ? Strip : bars.First(bar => bar.Card == card).Width;

    // What the docked panels take from a side of the workspace
    private double Docked(DockSide side, Card? without = null) => canvasOnly ? 0
        : SidePanels.Where(card => card != without && !Floating(card) && SideOf(card) == side).Sum(SideWidth);

    private void SetupSides()
    {
        dockZone.Background = (Brush)FindResource("AccentSoft");
        dockZone.BorderBrush = (Brush)FindResource("Accent");
        dockZone.VerticalAlignment = VerticalAlignment.Stretch;
        AutomationProperties.SetAutomationId(dockZone, "DockZone");
        Panel.SetZIndex(dockZone, 1);
        Workspace.Children.Add(dockZone);
        Workspace.SizeChanged += (_, _) => PlaceSides();
        PlaceSides();
    }

    private Thumb CreateSideGrip(Card card)
    {
        var grip = new Thumb { Template = (ControlTemplate)FindResource("SideGrip"), Cursor = Cursors.SizeAll, Focusable = false, MinWidth = 22, MinHeight = 24 };
        AutomationProperties.SetAutomationId(grip, card.Name + "Grip");
        grip.DragStarted += (_, _) => StartSide(card.Name, Mouse.GetPosition(Workspace));
        grip.DragDelta += (_, _) => DragSide(Mouse.GetPosition(Workspace));
        grip.DragCompleted += (_, e) => EndSide(e.Canceled);
        grip.PreviewMouseDoubleClick += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left) return;
            e.Handled = true;
            Fold(card, !Folded(card));
        };
        grip.MouseRightButtonUp += (_, e) => { e.Handled = true; SideMenu(card.Name).IsOpen = true; };
        return grip;
    }

    // Public for the tests, as the canvas gestures: they have no mouse. Points are in the workspace.
    public void StartSide(string name, Point at)
    {
        var card = SidePanels.First(card => card.Name == name);
        sideDrag = new(card, LayoutOf(card), at, at - (Vector)card.TranslatePoint(new Point(), Workspace));
    }

    public void DragSide(Point at)
    {
        if (sideDrag is not { } drag) return;
        if (!drag.Moved && (at - drag.From).Length < DragThreshold) return;
        // A folded column is grabbed anywhere along its height, the head it turns into is small: it comes to the mouse
        if (!drag.Moved && Folded(drag.Card) && !drag.Before.Floating) sideDrag = drag = drag with { Offset = new(14, 14) };
        drag.Moved = true;
        foreach (var card in SidePanels) Panel.SetZIndex(card, card == drag.Card ? 2 : Floating(card) ? 1 : 0);
        settings.Panels[drag.Card.Name] = LayoutOf(drag.Card) with { Floating = true, X = at.X - drag.Offset.X, Y = at.Y - drag.Offset.Y };
        ApplyBar(bars.First(bar => bar.Card == drag.Card));
        drag.Zone = SideDock.Zone(at.X, Workspace.ActualWidth, Docked(DockSide.Left, drag.Card), Docked(DockSide.Right, drag.Card));
        ShowDockZone(drag);
    }

    // cancel: Windows took the mouse away in the middle of the drag
    public void EndSide(bool cancel = false)
    {
        if (sideDrag is not { } drag) return;
        sideDrag = null;
        dockZone.Visibility = Visibility.Collapsed;
        if (!drag.Moved) return;
        SetBar(bars.First(bar => bar.Card == drag.Card), cancel ? drag.Before
            : drag.Zone is { } side ? drag.Before with { Floating = false, X = null, Y = null, Side = side }
            : Kept(drag.Card));
    }

    // Saved where the panel is seen, not where the mouse went past the window's edge
    private PanelLayout Kept(Card card)
    {
        var layout = LayoutOf(card);
        var (x, y) = Corner(card, layout);
        return layout with { X = x, Y = y };
    }

    private (double X, double Y) Corner(Card card, PanelLayout layout)
    {
        double width = Folded(card) ? card.ActualWidth : SideWidth(card);
        return SideDock.Keep(layout.X ?? 0, layout.Y ?? 0, width, Workspace.ActualWidth, Workspace.ActualHeight);
    }

    private void ShowDockZone(SideDrag drag)
    {
        dockZone.Visibility = drag.Zone is null ? Visibility.Collapsed : Visibility.Visible;
        if (drag.Zone is not { } side) return;
        bool left = side == DockSide.Left;
        double edge = Before(drag.Card, side);
        dockZone.Width = SideWidth(drag.Card);
        dockZone.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        dockZone.Margin = new(left ? edge : 0, 0, left ? 0 : edge, 0);
        dockZone.BorderThickness = new(left ? 0 : 3, 0, left ? 3 : 0, 0);
    }

    // With both panels at one side the one whose own side it is stands at the window's edge
    private double Before(Card card, DockSide side) => Home(card) == side ? 0 : Docked(side, card);

    // Off its side or back to it, or to the side given: the menus' way, without a mouse
    public void DetachSide(string name, bool detach, DockSide? side = null)
    {
        var card = SidePanels.First(card => card.Name == name);
        var layout = LayoutOf(card);
        var to = side ?? SideOf(card);
        double x = to == DockSide.Left ? Docked(to, card) + ArrangeInset + SideDock.Reach : Workspace.ActualWidth - Docked(to, card) - SideWidth(card) - SideDock.Reach;
        SetBar(bars.First(bar => bar.Card == card), detach ? layout with { Floating = true, X = x, Y = SideDock.Reach } : layout with { Floating = false, X = null, Y = null, Side = to });
    }

    public ContextMenu SideMenu(string name)
    {
        var card = SidePanels.First(card => card.Name == name);
        var menu = Menu(card);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, Loc.T("DetachPanel"), () => DetachSide(name, true), !Floating(card));
        Item(menu, Loc.T("DockLeft"), () => DetachSide(name, false, DockSide.Left), Floating(card) || SideOf(card) != DockSide.Left);
        Item(menu, Loc.T("DockRight"), () => DetachSide(name, false, DockSide.Right), Floating(card) || SideOf(card) != DockSide.Right);
        Item(menu, Loc.T(Folded(card) ? "ExpandBar" : "FoldBar"), () => Fold(card, !Folded(card)));
        return menu;
    }

    private void PlaceSides()
    {
        if (dockZone.Parent is null) return;  // the panels are still being set up
        foreach (var card in SidePanels)
        {
            var layout = LayoutOf(card);
            card.Visibility = canvasOnly || (Trying && layout.Floating) ? Visibility.Collapsed : Visibility.Visible;
            card.Flat = !layout.Floating;
            card.Background = (Brush)FindResource("Panel");  // the canvas does not show through a list
            if (layout.Floating)
            {
                foreach (var property in new[] { BorderThicknessProperty, Border.CornerRadiusProperty }) card.ClearValue(property);
                (card.HorizontalAlignment, card.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
                var (x, y) = Corner(card, layout);
                card.Margin = new(x, y, 0, 0);
                card.MaxHeight = SideDock.Height(y, Workspace.ActualHeight);
                // The lists have no height of their own; the inspector is as tall as its fields
                card.Height = card == LeftPanel && !layout.Folded ? Math.Min(FloatHeight, card.MaxHeight) : double.NaN;
                if (sideDrag?.Card != card && Panel.GetZIndex(card) == 0) Panel.SetZIndex(card, 1);
                continue;
            }
            bool left = SideOf(card) == DockSide.Left;
            double edge = canvasOnly ? 0 : Before(card, SideOf(card));
            card.CornerRadius = default;
            // Try keeps the head alone, so the panel ends under it
            card.BorderThickness = new(left ? 0 : 1, 0, left ? 1 : 0, Trying ? 1 : 0);
            card.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            card.VerticalAlignment = Trying ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            card.Margin = new(left ? edge : 0, 0, left ? 0 : edge, 0);
            (card.Height, card.MaxHeight) = (double.NaN, double.PositiveInfinity);
            Panel.SetZIndex(card, 0);
        }
        PlaceArrange();
    }
}

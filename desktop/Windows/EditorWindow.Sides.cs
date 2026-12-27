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
// it is flush with the edge and takes its width from the field. Let go over the other panel it shares its place, each
// behind a tab, and the inner edge changes the width (05-062, EditorWindow.SideTabs.cs). Let go past the window's edge it
// gets a window of its own (EditorWindow.SideWindows.cs).
public partial class EditorWindow
{
    private const double Strip = 36, FloatHeight = 560;
    // Alone: a tab was taken, not the head: its panel leaves the other one. Kept: what the settings held, to go back to
    private sealed record SideDrag(Card Card, PanelLayout Before, Point From, Point Offset, bool Alone, SideState Kept)
    {
        public bool Onto { get; set; }  // over the other panel: they will share its place
        public bool Moved { get; set; }
        public DockSide? Zone { get; set; }
        public WindowPlace? Out { get; set; }  // past the window's edge: its own window will stand there
        public double Scale { get; init; }     // of the panel's own window when the drag began
    }
    private SideDrag? sideDrag;
    private readonly Border dockZone = new() { IsHitTestVisible = false, Visibility = Visibility.Collapsed };

    private IEnumerable<Card> SidePanels => [LeftPanel, RightPanel];
    private static DockSide Home(Card card) => card.Name == "LeftPanel" ? DockSide.Left : DockSide.Right;
    private DockSide SideOf(Card card) => LayoutOf(card).Side ?? Home(card);
    private bool Floating(Card card) => LayoutOf(card).Floating;
    private bool Trying => session?.Trying == true;
    private bool sidesTrying;  // what they were last placed for

    // The canvas alone and Try, where they have nothing to show
    private bool SidesHidden => canvasOnly || Trying;
    private double SideWidth(Card card) => Folded(card) ? Strip : OpenWidth(card);

    // The Control Panel stands between the docked panels, not over them (05-042): they start as high as it does, above
    // the workspace, whose top is under it
    private double AboveField => ControlStrip.Visibility == Visibility.Visible ? ControlStrip.ActualHeight : 0;

    // What the docked panels take from a side of the workspace. Each width is rounded to the screen's pixels as the layout
    // rounds the panel itself: the sum rounded at once left a pixel of the canvas between two of them (05-053)
    private double Docked(DockSide side, Card? without = null) => SidesHidden ? 0
        : SidePanels.Where(card => card != without && !Behind(card) && !(Tabbed && without is not null) && !Floating(card) && !Own(card) && SideOf(card) == side).Sum(card => Math.Round(SideWidth(card) * PixelScale) / PixelScale);

    private double PixelScale => VisualTreeHelper.GetDpi(this).DpiScaleX;

    private void SetupSides()
    {
        dockZone.Themed(Border.BackgroundProperty, "AccentSoft").Themed(Border.BorderBrushProperty, "Accent");
        dockZone.VerticalAlignment = VerticalAlignment.Stretch;
        AutomationProperties.SetAutomationId(dockZone, "DockZone");
        Panel.SetZIndex(dockZone, 1);
        Workspace.Children.Add(dockZone);
        SetupSideTabs();
        SetupSideWindows();
        Workspace.SizeChanged += (_, _) => PlaceSides();
        DpiChanged += (_, _) => PlaceSides();
        PlaceSides();
    }

    private Thumb CreateSideGrip(Card card)
    {
        var grip = new Thumb { Template = (ControlTemplate)FindResource("SideGrip"), Cursor = Cursors.SizeAll, Focusable = false, MinWidth = 22, MinHeight = 24 };
        AutomationProperties.SetAutomationId(grip, card.Name + "Grip");
        grip.DragStarted += (_, _) => StartSide(card.Name, Pointer(Workspace));
        grip.DragDelta += (_, _) => DragSide(Pointer(Workspace));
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
    // tab: the panel is taken by its tab
    public void StartSide(string name, Point at, bool tab = false)
    {
        var card = SidePanels.First(card => card.Name == name);
        sideDrag = new(card, LayoutOf(card), at, at - (Vector)PlaceOf(card).TopLeft, tab && Tabbed, KeepSides()) { Scale = WindowOf(card)?.Scale ?? PixelScale };
    }

    public void DragSide(Point at)
    {
        if (sideDrag is not { } drag) return;
        if (!drag.Moved && (at - drag.From).Length < DragThreshold) return;
        // A folded column is grabbed anywhere along its height, the head it turns into is small: it comes to the mouse
        bool own = drag.Before.Own;
        if (!drag.Moved && Folded(drag.Card) && !drag.Before.Floating && !own) sideDrag = drag = drag with { Offset = new(14, 14) };
        if (!drag.Moved && drag.Alone && !own) PartSide(drag.Card);
        drag.Moved = true;
        if (!own)
        {
            foreach (var card in SidePanels) Panel.SetZIndex(card, card == drag.Card ? 2 : Floating(card) ? 1 : 0);
            Put(drag.Card, LayoutOf(drag.Card) with { Floating = true, X = at.X - drag.Offset.X, Y = at.Y - drag.Offset.Y });
            ApplyBar(bars.First(bar => bar.Card == drag.Card));
        }
        else if (!drag.Alone) MoveOwn(drag, at);
        var other = Other(drag.Card);
        var place = PlaceOf(other);
        drag.Onto = !Tabbed && other.IsVisible && SideDock.Over(at.X, at.Y, place.X, place.Y, place.Width, place.Height);
        bool past = PastEdge(at);
        // A panel with its own window takes it along; a tab taken off that window shows where the new one will be
        drag.Out = drag.Onto || (own && (!drag.Alone || PlaceOf(drag.Card).Contains(at))) || !(past || own) ? null : NewPlace(drag, at);
        drag.Zone = drag.Onto || past || (own && drag.Alone && drag.Out is null) ? null : SideDock.Zone(at.X, Workspace.ActualWidth, Docked(DockSide.Left, drag.Card) + ArrangeInset(DockSide.Left),
            Docked(DockSide.Right, drag.Card) + ArrangeInset(DockSide.Right));
        if (drag.Zone is not null) drag.Out = null;
        ShowGhost(drag.Onto && Own(other) ? ScreenRect(other) : drag.Out);
        if (drag.Onto && !Own(other)) ShowTabZone(place);
        else ShowDockZone(drag.Zone, SideWidth(drag.Card), drag.Zone is { } side ? Before(drag.Card, side) : 0, AboveField);
    }

    // cancel: Windows took the mouse away in the middle of the drag
    public void EndSide(bool cancel = false)
    {
        if (sideDrag is not { } drag) return;
        sideDrag = null;
        ShowDockZone(null, 0, 0);
        ShowGhost(null);
        if (!drag.Moved) return;
        if (cancel) { TakeBack(drag.Kept); StandOwn(drag.Card); return; }
        if (drag.Onto) { JoinSide(drag.Card.Name); return; }
        var bar = bars.First(bar => bar.Card == drag.Card);
        var home = drag.Before with { Floating = false, Own = false, X = null, Y = null };
        bool own = drag.Before.Own;
        if (own && drag.Zone is null && drag.Out is null) { if (!drag.Alone) KeepOwn(drag.Card); return; }  // moved with its window; or the tab was let go on it
        if (own && drag.Alone) PartSide(drag.Card);
        SetBar(bar, drag.Zone is { } side ? home with { Side = side } : drag.Out is { } place ? home with { Own = true, Place = place } : Kept(drag.Card));
        if (drag.Out is not null) StandOwn(drag.Card);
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
        // While dragged it keeps under the mouse, which took a docked head above the workspace; let go it stands clear of the Control Panel
        double above = sideDrag?.Card == card ? AboveField : 0;
        var (x, y) = SideDock.Keep(layout.X ?? 0, (layout.Y ?? 0) + above, width, Workspace.ActualWidth, Workspace.ActualHeight + above);
        return (x, y - above);
    }

    // Where what is dragged will stand: at a side, that far from the window's edge
    private void ShowDockZone(DockSide? zone, double width, double edge, double above = 0)
    {
        dockZone.Visibility = zone is null ? Visibility.Collapsed : Visibility.Visible;
        if (zone is not { } side) return;
        bool left = side == DockSide.Left;
        (dockZone.VerticalAlignment, dockZone.Height) = (VerticalAlignment.Stretch, double.NaN);
        dockZone.Width = width;
        dockZone.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        dockZone.Margin = new(left ? edge : 0, -above, left ? 0 : edge, 0);
        dockZone.BorderThickness = new(left ? 0 : 3, 0, left ? 3 : 0, 0);
    }

    // Over the other panel: all of it
    private void ShowTabZone(Rect place)
    {
        dockZone.Visibility = Visibility.Visible;
        (dockZone.HorizontalAlignment, dockZone.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
        (dockZone.Width, dockZone.Height) = (place.Width, place.Height);
        dockZone.Margin = new(place.X, place.Y, 0, 0);
        dockZone.BorderThickness = new(3);
    }

    // With both panels at one side the one whose own side it is stands at the window's edge
    private double Before(Card card, DockSide side) => Tabbed || Home(card) == side ? 0 : Docked(side, card);

    // Off its side or back to it, or to the side given: the menus' way, without a mouse
    public void DetachSide(string name, bool detach, DockSide? side = null)
    {
        var card = SidePanels.First(card => card.Name == name);
        var layout = LayoutOf(card);
        var to = side ?? SideOf(card);
        double inner = Docked(to, card) + ArrangeInset(to) + SideDock.Reach;
        double x = to == DockSide.Left ? inner : Workspace.ActualWidth - inner - SideWidth(card);
        SetBar(bars.First(bar => bar.Card == card), detach ? layout with { Floating = true, Own = false, X = x, Y = SideDock.Reach } : layout with { Floating = false, Own = false, X = null, Y = null, Side = to });
    }

    public ContextMenu SideMenu(string name)
    {
        var card = SidePanels.First(card => card.Name == name);
        var menu = Menu(card);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, Loc.T("DetachPanel"), () => DetachSide(name, true), !Floating(card));
        Item(menu, Loc.T("OwnWindow"), () => OwnSide(name), !Own(card));
        Item(menu, Loc.T("DockLeft"), () => DetachSide(name, false, DockSide.Left), Floating(card) || Own(card) || SideOf(card) != DockSide.Left);
        Item(menu, Loc.T("DockRight"), () => DetachSide(name, false, DockSide.Right), Floating(card) || Own(card) || SideOf(card) != DockSide.Right);
        Item(menu, Loc.T(Tabbed ? "PartTabs" : "JoinTabs"), () => { if (Tabbed) SplitSides(); else JoinSide(name); });
        Item(menu, Loc.T(Folded(card) ? "ExpandBar" : "FoldBar"), () => Fold(card, !Folded(card)));
        if (card == RightPanel) Item(menu, Loc.T("CustomizeSections"), () => CustomizeSections(true), session.CanEdit && !ArrangingSections);
        return menu;
    }

    private void PlaceSides()
    {
        if (dockZone.Parent is null) return;  // the panels are still being set up
        sidesTrying = Trying;
        HostSides();
        foreach (var card in SidePanels)
        {
            var layout = LayoutOf(card);
            if (layout.Own) { DressOwn(card); continue; }
            card.Visibility = SidesHidden || Behind(card) ? Visibility.Collapsed : Visibility.Visible;
            if (!layout.Folded) card.Width = SideWidth(card);  // a wide one gives way in a narrow window
            card.Flat = !layout.Floating;
            card.Themed(Border.BackgroundProperty, "Panel");  // the canvas does not show through a list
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
            card.BorderThickness = new(left ? 0 : 1, 0, left ? 1 : 0, 0);
            card.HorizontalAlignment = left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            card.VerticalAlignment = VerticalAlignment.Stretch;
            card.Margin = new(left ? edge : 0, -AboveField, left ? 0 : edge, 0);
            (card.Height, card.MaxHeight) = (double.NaN, double.PositiveInfinity);
            Panel.SetZIndex(card, 0);
        }
        ControlStrip.Margin = new(Docked(DockSide.Left), 0, Docked(DockSide.Right), 0);
        PlaceArrange();
        PlaceSideEdges();
        FitTabs();
    }
}

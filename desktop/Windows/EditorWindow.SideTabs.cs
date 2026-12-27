using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The side panels in one place, as Adobe's panel groups (05-062): each behind its tab. A press on a tab shows its panel,
// a tab dragged off takes the panel out, the head beside the tabs moves both. The inner edge changes the width.
public partial class EditorWindow
{
    private sealed record SideState(string? Tab, PanelLayout? Left, PanelLayout? Right);
    private readonly Dictionary<Card, Thumb> sideEdges = [];
    private Card? heldPanel;    // by its tab, under the pressed mouse
    private double edgeOffset;  // from the mouse to the edge it holds

    private bool Tabbed => settings.SideTab is not null;
    private bool Behind(Card card) => Tabbed && settings.SideTab != card.Name;
    private Card Other(Card card) => card == LeftPanel ? RightPanel : LeftPanel;
    private bool SideSeen(Card card) => !Folded(card) && !Behind(card);

    // The two lists can be narrower than the inspector, whose fields stand in pairs
    private static double Narrowest(Card card) => card.Name == "LeftPanel" ? 200 : 252;
    private double UsualWidth(Card card) => bars.FirstOrDefault(bar => bar.Card == card)?.Width ?? card.Width;  // not set up yet
    private double OwnWidth(Card card) => SideDock.Width(LayoutOf(card).Width ?? UsualWidth(card), Narrowest(card), UsualWidth(card), Workspace.ActualWidth);
    // In one place the wider one decides, so that a tab does not move the canvas. Apart each has its own again.
    private double OpenWidth(Card card) => Tabbed ? Math.Max(OwnWidth(LeftPanel), OwnWidth(RightPanel)) : OwnWidth(card);

    private void SetupSideTabs()
    {
        foreach (var card in SidePanels)
        {
            card.SizeChanged += (_, _) => PlaceSideEdges();  // a floating inspector is as tall as its fields
            card.MouseMove += (_, e) => { if (heldPanel == card) DragSide(Pointer(Workspace)); };
            card.PreviewMouseLeftButtonUp += (_, _) =>
            {
                if (heldPanel != card) return;
                heldPanel = null;
                card.ReleaseMouseCapture();
                EndSide();
            };
            card.LostMouseCapture += (_, _) =>
            {
                if (heldPanel != card || card.IsMouseCaptured) return;
                heldPanel = null;
                EndSide(cancel: true);
            };
            var edge = new Thumb { Template = (ControlTemplate)FindResource("SideEdge"), Cursor = Cursors.SizeWE, Focusable = false, Width = 6 };
            AutomationProperties.SetAutomationId(edge, card.Name + "Edge");
            edge.DragStarted += (_, _) => edgeOffset = EdgeOf(card) - Mouse.GetPosition(Workspace).X;
            edge.DragDelta += (_, _) => WidenSide(card.Name, Mouse.GetPosition(Workspace).X + edgeOffset);
            edge.DragCompleted += (_, _) => EndWiden();
            edge.PreviewMouseDoubleClick += (_, e) =>
            {
                if (e.ChangedButton != MouseButton.Left) return;
                e.Handled = true;
                UsualSide(card.Name);
            };
            sideEdges[card] = edge;
            Workspace.Children.Add(edge);
        }
    }

    // ---------- Tabs ----------

    // The same two on both panels: only the panel in front is seen
    private StackPanel CreateSideTabs(Card owner)
    {
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new(6, 0, 0, 0) };
        foreach (var (card, label) in new[] { (LeftPanel, "LayersBar"), (RightPanel, "InspectorBar") })
        {
            var tab = new RadioButton { Style = (Style)FindResource("SideTab"), IsChecked = card == owner };
            tab.SetBinding(ContentControl.ContentProperty, new Binding($"[{label}]") { Source = Loc.Instance, Mode = BindingMode.OneWay });
            tab.SetBinding(ToolTipProperty, new Binding("[SideTabTip]") { Source = Loc.Instance, Mode = BindingMode.OneWay });
            AutomationProperties.SetAutomationId(tab, $"{owner.Name}.{card.Name}Tab");
            tab.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; HoldTab(card, Pointer(Workspace)); };
            tab.MouseRightButtonUp += (_, e) => { e.Handled = true; SideMenu(owner.Name).IsOpen = true; };
            // A screen reader chose it: the tabs of the other panel are seen next, these stay as they are
            tab.Checked += (_, _) =>
            {
                if (card == owner) return;
                ((RadioButton)tabs.Children[owner == LeftPanel ? 0 : 1]).IsChecked = true;
                SeeSide(card, true);
            };
            tabs.Children.Add(tab);
        }
        return tabs;
    }

    // The panel comes forward at the press, as in Adobe, and holds the mouse: the head with the tabs may go away
    private void HoldTab(Card card, Point at)
    {
        SeeSide(card, true);
        UpdateLayout();
        if (!card.CaptureMouse()) return;
        heldPanel = card;
        StartSide(card.Name, at, tab: true);
    }

    // Public for the tests and the menus
    public void ShowSide(string name) => SeeSide(SidePanels.First(card => card.Name == name), true);

    private void SeeSide(Card card, bool seen)
    {
        if (!seen) { Fold(card, true); return; }
        if (Behind(card))
        {
            fields.Finish();  // what is being typed is applied before its field goes
            if (ArrangingSections && card != RightPanel) Customize(false);
            settings.SideTab = card.Name;
            ApplyBar(bars.First(bar => bar.Card == card));
            settings.Save();
        }
        if (Folded(card)) Fold(card, false);
    }

    // The panel takes the place of the other one, in front of it
    public void JoinSide(string name)
    {
        if (Tabbed) return;
        var card = SidePanels.First(card => card.Name == name);
        var place = LayoutOf(Other(card)) with { Folded = false, Side = SideOf(Other(card)) };
        if (card != RightPanel) fields.Finish();
        if (ArrangingSections && card != RightPanel) Customize(false);
        settings.SideTab = card.Name;
        SetBar(bars.First(bar => bar.Card == card), place);
    }

    // Each at its own edge again
    public void SplitSides()
    {
        if (!Tabbed) return;
        bool folded = Folded(LeftPanel);
        settings.SideTab = null;
        foreach (var card in SidePanels) SetBar(bars.First(bar => bar.Card == card), LayoutOf(card) with { Folded = folded, Floating = false, Own = false, X = null, Y = null, Side = null });
    }

    private void ToggleSideTabs()
    {
        ShowCanvasOnly(false);
        if (Tabbed) SplitSides(); else JoinSide(LeftPanel.Name);
    }

    // The panel leaves its place to the other one. Both keep the layout they shared, but a window of its own stays with
    // the other; the caller gives this one its own.
    private void PartSide(Card card)
    {
        if (!Tabbed) return;
        var (own, others) = (LayoutOf(card), LayoutOf(Other(card)));
        settings.SideTab = null;
        settings.Panels[card.Name] = own with { Own = false };
        settings.Panels[Other(card).Name] = others;
        foreach (var bar in bars.Where(bar => bar.Fold is not null)) ApplyBar(bar);
    }

    // A layout for the panel, and for the one it shares the place with. The widths stay their own.
    private void Put(Card card, PanelLayout layout)
    {
        if (!Tabbed || !SidePanels.Contains(card)) { settings.Panels[card.Name] = layout; return; }
        foreach (var one in SidePanels.ToList()) settings.Panels[one.Name] = layout with { Width = LayoutOf(one).Width };
    }

    private SideState KeepSides() => new(settings.SideTab, settings.Panels.GetValueOrDefault(LeftPanel.Name), settings.Panels.GetValueOrDefault(RightPanel.Name));

    private void TakeBack(SideState kept)
    {
        settings.SideTab = kept.Tab;
        foreach (var (card, layout) in new[] { (LeftPanel, kept.Left), (RightPanel, kept.Right) })
            if (layout is null) settings.Panels.Remove(card.Name); else settings.Panels[card.Name] = layout;
        foreach (var bar in bars.Where(bar => bar.Fold is not null)) ApplyBar(bar);
        settings.Save();
        if (fitted) Fit();
    }

    // ---------- Width ----------

    private bool GrowsLeft(Card card) => !Floating(card) && SideOf(card) == DockSide.Right;
    private double EdgeOf(Card card)
    {
        if (Floating(card)) return card.Margin.Left + SideWidth(card);
        double outer = Before(card, SideOf(card)) + SideWidth(card);
        return GrowsLeft(card) ? Workspace.ActualWidth - outer : outer;
    }

    // Public for the tests. x: where the edge goes, in the workspace. In one place both get the width.
    public void WidenSide(string name, double x)
    {
        var card = SidePanels.First(card => card.Name == name);
        double width = GrowsLeft(card) ? SideWidth(card) + EdgeOf(card) - x : SideWidth(card) + x - EdgeOf(card);
        SetWidth(card, one => SideDock.Width(width, Tabbed ? SidePanels.Max(Narrowest) : Narrowest(one), UsualWidth(one), Workspace.ActualWidth));
    }

    public void EndWiden()
    {
        settings.Save();
        if (fitted) Fit();
    }

    public void UsualSide(string name)
    {
        SetWidth(SidePanels.First(card => card.Name == name), _ => null);
        EndWiden();
    }

    private void SetWidth(Card card, Func<Card, double?> width)
    {
        foreach (var one in SidePanels.Where(one => Tabbed || one == card).ToList())
            settings.Panels[one.Name] = (settings.Panels.GetValueOrDefault(one.Name) ?? new()) with { Width = width(one) };
        ApplyBar(bars.First(bar => bar.Card == card));
    }

    private void PlaceSideEdges()
    {
        foreach (var (card, edge) in sideEdges)
        {
            edge.Visibility = SidesHidden || Own(card) || !SideSeen(card) || (sideDrag is { Moved: true } drag && drag.Card == card) ? Visibility.Collapsed : Visibility.Visible;
            if (edge.Visibility != Visibility.Visible) continue;
            bool floats = Floating(card);
            edge.ToolTip = Loc.T("SideEdge");
            AutomationProperties.SetName(edge, Loc.T("SideEdge"));
            edge.HorizontalAlignment = HorizontalAlignment.Left;
            edge.VerticalAlignment = floats ? VerticalAlignment.Top : VerticalAlignment.Stretch;
            // Under the rounded corners there is nothing to take
            edge.Height = floats && card.ActualHeight > 24 ? card.ActualHeight - 24 : double.NaN;
            edge.Margin = new(EdgeOf(card) - (GrowsLeft(card) ? 4 : 2), floats ? card.Margin.Top + 12 : 0, 0, 0);
            Panel.SetZIndex(edge, Panel.GetZIndex(card));
        }
    }
}

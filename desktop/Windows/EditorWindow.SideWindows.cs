using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Core.Panels;

namespace Editor.Windows;

// The side panels in windows of their own (05-015), for a second monitor: let go past the window's edge, or by the menus. The
// cards themselves move between the windows, with all they hold; in tabs both stand in one. The keys work there as in
// the editor's window. The home page, Try and the canvas alone put the windows away with the panels.
public partial class EditorWindow
{
    private const double OwnHead = 28, OwnHeight = 640, OwnLeast = 160;
    private readonly List<PanelWindow> sideWindows = [];
    private readonly Dictionary<Card, int> sideOrder = [];  // among the workspace's parts
    private ScreenGhost? ghost;
    private bool held;     // Settings or About is open
    private bool leaving;  // the editor's window is closing, the panels keep their places

    public IReadOnlyList<Window> SideWindows => sideWindows;

    private bool Own(Card card) => LayoutOf(card).Own;
    private PanelWindow? WindowOf(Card card) => sideWindows.FirstOrDefault(window => window.Room.Children.Contains(card));

    private void SetupSideWindows()
    {
        foreach (var card in SidePanels) sideOrder[card] = Workspace.Children.IndexOf(card);
        Loaded += (_, _) => PlaceSides();  // a window can belong only to one that is already there
        Workspace.IsVisibleChanged += (_, _) => ShowSideWindows();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        leaving = !e.Cancel;
    }

    // Every card into the window its layout names
    private void HostSides()
    {
        foreach (var card in SidePanels)
        {
            bool own = Own(card) && IsLoaded && !leaving, fresh = false;
            var window = own ? (Tabbed ? WindowOf(LeftPanel) ?? WindowOf(RightPanel) : WindowOf(card) is { Room.Children.Count: 1 } alone ? alone : null) : null;
            if (own && window is null)
            {
                window = OpenSideWindow();
                fresh = true;
            }
            var room = window?.Room ?? Workspace;
            if (card.Parent == room) continue;
            fields.Finish();
            ((Panel)card.Parent).Children.Remove(card);
            if (window is null) Workspace.Children.Insert(Math.Min(sideOrder[card], Workspace.Children.Count), card);
            else room.Children.Add(card);
            if (fresh) StandOwn(card);
        }
        foreach (var empty in sideWindows.Where(window => window.Room.Children.Count == 0).ToList())
        {
            sideWindows.Remove(empty);
            empty.Release();
        }
    }

    private PanelWindow OpenSideWindow()
    {
        var window = new PanelWindow(this);
        FieldEditor.SetCurrent(window, fields);
        TintFrame(window);
        window.PreviewKeyDown += KeyPressed;
        window.PreviewKeyUp += KeyReleased;
        window.Deactivated += (_, _) => { LetHandGo(); ShowAlt(ModifierKeys.None); };
        window.Resized += () => KeepOwn(FrontOf(window));
        window.MonitorsChanged += () => StandOwn(FrontOf(window));
        window.Returned += () => { if (FrontOf(window) is { } card) DetachSide(card.Name, false); };
        sideWindows.Add(window);
        return window;
    }

    private Card? FrontOf(PanelWindow window) => window.Room.Children.OfType<Card>().FirstOrDefault(card => !Behind(card));

    // The window gives the panel its frame: the card fills it
    private void DressOwn(Card card)
    {
        card.Visibility = !IsLoaded || SidesHidden || Behind(card) ? Visibility.Collapsed : Visibility.Visible;
        card.Flat = true;
        card.Themed(Border.BackgroundProperty, "Panel");
        (card.BorderThickness, card.CornerRadius, card.Margin) = (default, default, default);
        (card.HorizontalAlignment, card.VerticalAlignment) = (HorizontalAlignment.Stretch, VerticalAlignment.Stretch);
        (card.Width, card.Height, card.MaxHeight) = (double.NaN, double.NaN, double.PositiveInfinity);
        if (WindowOf(card) is not { } window) return;
        LabelBar(bars.First(bar => bar.Card == card));
        if (window.Folded != Folded(card)) StandOwn(card);
        ShowSideWindows();
    }

    private void ShowSideWindows()
    {
        bool shown = IsLoaded && Workspace.IsVisible && !SidesHidden && !leaving;
        var here = Screens.PlaceOf(this);
        foreach (var window in sideWindows.ToList())
        {
            bool show = shown && !(held && window.Place.Meets(here));
            if (show && !window.IsVisible) window.Show(); else if (!show && window.IsVisible) window.Hide();
        }
    }

    // Settings and About are over the editor, which waits. A window that stands on the editor's own would cover them: it is away meanwhile
    private void HoldSideWindows(bool hold)
    {
        held = hold;
        foreach (var window in sideWindows) (window.Room.IsHitTestVisible, window.Room.Opacity) = (!hold, hold ? 0.4 : 1);
        ShowSideWindows();
    }

    // To its saved place, or near it when that monitor is gone
    private void StandOwn(Card? card)
    {
        if (card is null || WindowOf(card) is not { } window || LayoutOf(card).Place is not { } place) return;
        window.Folded = Folded(card);
        window.Stand(place.Keep(Screens.Areas(), (int)Math.Round(OwnHead * window.Scale)), Tabbed ? SidePanels.Max(Narrowest) : Narrowest(card), OwnLeast, OwnHead);
    }

    // Where the user left the window
    private void KeepOwn(Card? card)
    {
        if (card is null || WindowOf(card) is not { } window) return;
        var layout = LayoutOf(card);
        Put(card, layout with { Place = layout is { Folded: true, Place: { } open } ? window.Place with { Height = open.Height } : window.Place });
        settings.Save();
    }

    private void ToggleOwn(Card card)
    {
        ShowCanvasOnly(false);
        if (Own(card) && !Tabbed) { DetachSide(card.Name, false); return; }
        PartSide(card);  // the panel named, not the one it shares the place with
        OwnSide(card.Name);
    }

    // Into its own window without a mouse: where that window was last, at first where the panel stands, a little off its edge
    public void OwnSide(string name)
    {
        var card = SidePanels.First(card => card.Name == name);
        var layout = LayoutOf(card);
        if (layout.Own) return;
        var at = PlaceOf(card).TopLeft + (layout.Floating ? default : new Vector(SideOf(card) == DockSide.Left ? SideDock.Reach : -SideDock.Reach, SideDock.Reach));
        SetBar(bars.First(bar => bar.Card == card), layout with { Own = true, Floating = false, Folded = false, X = null, Y = null, Place = layout.Place ?? NewPlace(card, Workspace.PointToScreen(at)) });
    }

    // ---------- Dragging ----------

    private bool PastEdge(Point at)
    {
        var room = new Rect(TopRoot.TranslatePoint(new Point(), Workspace), TopRoot.RenderSize);
        return SideDock.Out(at.X, at.Y, room.Left, room.Top, room.Right, room.Bottom);
    }

    private WindowPlace NewPlace(Card card, Point corner)
    {
        double scale = Screens.ScaleAt(corner);
        return new((int)Math.Round(corner.X), (int)Math.Round(corner.Y), (int)Math.Round(OpenWidth(card) * scale), LayoutOf(card).Place?.Height ?? (int)Math.Round(OwnHeight * scale));
    }

    // Where the corner comes so that the mouse holds the panel by the same point, on a monitor of another scale too
    private Point CornerUnder(SideDrag drag, Point at, double scale) => Workspace.PointToScreen(at) - (Vector)drag.Offset * (PixelScale / drag.Scale * scale);

    private WindowPlace NewPlace(SideDrag drag, Point at) => NewPlace(drag.Card, CornerUnder(drag, at, Screens.ScaleAt(Workspace.PointToScreen(at))));

    private void MoveOwn(SideDrag drag, Point at)
    {
        if (WindowOf(drag.Card) is { } window) window.MoveTo(CornerUnder(drag, at, window.Scale));
    }

    private void ShowGhost(WindowPlace? place)
    {
        if (place is null) { ghost?.Hide(); return; }
        (ghost ??= new(this)).Stand(place);
    }

    // ---------- Points across the windows ----------

    // The mouse, wherever it is: a panel may be in another window than the workspace
    private static Point Pointer(UIElement of) => of.PointFromScreen(Screens.Mouse);

    private static Point Across(UIElement from, Point at, UIElement to) =>
        PresentationSource.FromVisual(from) == PresentationSource.FromVisual(to) ? from.TranslatePoint(at, to) : to.PointFromScreen(from.PointToScreen(at));

    // In the workspace's points
    private Rect PlaceOf(FrameworkElement part) => PresentationSource.FromVisual(part) is null ? Rect.Empty
        : new(Across(part, new Point(), Workspace), Across(part, new Point(part.ActualWidth, part.ActualHeight), Workspace));

    private static WindowPlace ScreenRect(FrameworkElement part)
    {
        Point from = part.PointToScreen(new Point()), to = part.PointToScreen(new Point(part.ActualWidth, part.ActualHeight));
        return new((int)from.X, (int)from.Y, (int)(to.X - from.X), (int)(to.Y - from.Y));
    }
}

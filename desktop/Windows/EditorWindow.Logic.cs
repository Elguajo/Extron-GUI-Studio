using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;

namespace Editor.Windows;

// Logic's own menus (05-084). What a link may be is EditorSession's to say.
public partial class EditorWindow
{
    private const double ClickReach = 3;
    private Point? clickedFrom;  // a press between the screens that has not become a pan
    private LinkSet? copiedLinks;  // kept while the window is open, as the copied look
    private ICanvasTool? looseTool;  // the arrow stays in sight while the menu asks where it leads

    // Where an arrow let go in the empty leads. Public for the tests.
    public ContextMenu? LinkMenu { get; private set; }

    private void CopyLinks()
    {
        copiedLinks = session.SelectionLinks;
        Say(Loc.Format("LinksCopied", copiedLinks!.Links.Count));
    }

    private void AskTarget(ICanvasTool held, IReadOnlyList<string> sources, Point at)
    {
        var menu = LinkMenu = Menu(Surface);
        (menu.Placement, menu.HorizontalOffset, menu.VerticalOffset) = (PlacementMode.Relative, at.X, at.Y);
        Targets(menu, sources);
        if (!Surface.IsVisible) return;  // a window the tests do not show
        looseTool = held;
        menu.Closed += (_, _) => { looseTool = null; Surface.Invalidate(); };
        menu.IsOpen = true;
    }

    // A new screen, or one of those there are
    private void Targets(ContextMenu menu, IReadOnlyList<string> sources)
    {
        menu.MaxHeight = 360;
        Item(menu, Loc.T("NewPage"), () => session.CreateLinksToNew(sources, popup: false));
        Item(menu, Loc.T("NewPopup"), () => session.CreateLinksToNew(sources, popup: true));
        menu.Items.Add(new Separator { Style = (Style)FindResource("MenuLine") });
        foreach (var screen in session.Screens.Where(screen => screen.Kind != ScreenKind.Offline))
            Item(menu, $"{screen.Name} · {Loc.T("Screen." + screen.Kind)}", () => session.CreateLinks(sources, screen.Key));
    }
}

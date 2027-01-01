using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace Editor.Windows;

// A page or popup dragged to another place in the list (05-134), as the layers are (LayerRows). Pages stay among the pages
// and popups among the popups: the line shows the nearest place it may have.
public partial class EditorWindow
{
    private (string Key, Point From, bool Moved)? screenDrag;
    private DispatcherTimer? screenScroll;  // while the drag is near the edge of a long list

    public bool ScreenDragging => screenDrag is { Moved: true };

    private void ScreenRowMove(object sender, MouseEventArgs e)
    {
        if (screenDrag is not { } drag) return;
        if (e.LeftButton != MouseButtonState.Pressed) { EndScreenDrag(); return; }
        var at = e.GetPosition(ScreenRows);
        if (!drag.Moved && (at - drag.From).Length < DragThreshold) return;
        if (!drag.Moved) ScreenRows.CaptureMouse();  // from the row, so letting go is no click
        DragScreen(drag.Key, at);
        e.Handled = true;
    }

    private void ScreenRowUp(object sender, MouseButtonEventArgs e)
    {
        if (!ScreenDragging) { screenDrag = null; return; }
        DropScreen(e.GetPosition(ScreenRows));
        e.Handled = true;
    }

    private void ScreenRowLost(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ScreenRows)) EndScreenDrag();
    }

    // Public with DropScreen for the tests, which have no mouse
    public void DragScreen(string key, Point at)
    {
        if (!screenList.CanRename(key)) return;
        if (!ScreenDragging)
        {
            screenDrag = (key, at, true);
            screenScroll = new(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, (_, _) => ScrollScreens(), Dispatcher);
        }
        int? gap = ScreenGap(key, at);
        ScreenMark.Visibility = gap is null ? Visibility.Collapsed : Visibility.Visible;
        if (gap is { } row) ScreenMark.Margin = new(0, Math.Clamp(row * ScreenRowHeight - 1, 0, Math.Max(0, ScreenRows.ActualHeight - 2)), 0, 0);
    }

    public void DropScreen(Point at)
    {
        string? key = ScreenDragging ? screenDrag!.Value.Key : null;
        int? gap = key is null ? null : ScreenGap(key, at);
        EndScreenDrag();
        if (gap is { } row && screenList.CanRename(key!)) screenList.Drop(key!, row);
    }

    private void EndScreenDrag()
    {
        screenDrag = null;
        screenScroll?.Stop();
        screenScroll = null;
        ScreenMark.Visibility = Visibility.Collapsed;
        if (ScreenRows.IsMouseCaptured) ScreenRows.ReleaseMouseCapture();
    }

    private double ScreenRowHeight => ScreenRows.Items.Count == 0 ? 0 : ScreenRows.ActualHeight / ScreenRows.Items.Count;

    // None beside the list, where letting go changes nothing
    private int? ScreenGap(string key, Point at) => ScreenRowHeight <= 0 || at.X < -24 || at.X > ScreenRows.ActualWidth + 24 ? null
        : screenList.GapFor(key, (int)Math.Round(at.Y / ScreenRowHeight));

    private void ScrollScreens()
    {
        if (screenDrag is { Moved: true } drag && ScreenRows.IsMouseCaptured && ScrollAtEdge(ScreensScroll)) DragScreen(drag.Key, Mouse.GetPosition(ScreenRows));
    }
}

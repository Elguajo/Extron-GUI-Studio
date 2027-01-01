using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Editor.Windows;

// The rows of the layer list under the mouse: dragged to another place in the stack (05-069), locked and hidden (05-071)
public partial class EditorWindow
{
    private (string Key, Point From, bool Moved)? rowDrag;
    private DispatcherTimer? rowScroll;  // while a drag is near the edge of a long list

    public bool RowDragging => rowDrag is { Moved: true };

    private void LayerRowDown(object sender, MouseButtonEventArgs e)
    {
        rowDrag = null;
        if (!session.CanEdit || e.OriginalSource is not DependencyObject at) return;
        // The nearest button: the lock and the eye have a click of their own, and so has a name being typed
        while (at is not null and not (Button or TextBox)) at = VisualTreeHelper.GetParent(at);
        if (at is Button { DataContext: SideRow { Key: { } key }, TemplatedParent: not Button })
        {
            if (e.ClickCount == 2 && Keyboard.Modifiers == ModifierKeys.None && layerList.CanRename && session.IsSelected(key)) e.Handled = NameRow(LayerRows, key);
            else rowDrag = (key, e.GetPosition(LayerRows), false);
        }
    }

    private void LayerRowMove(object sender, MouseEventArgs e)
    {
        if (rowDrag is not { } drag) return;
        if (e.LeftButton != MouseButtonState.Pressed) { EndRowDrag(); return; }
        var at = e.GetPosition(LayerRows);
        if (!drag.Moved && (at - drag.From).Length < DragThreshold) return;
        if (!drag.Moved) LayerRows.CaptureMouse();  // from the row, so letting go is no click
        DragRow(drag.Key, at);
        e.Handled = true;
    }

    private void LayerRowUp(object sender, MouseButtonEventArgs e)
    {
        if (!RowDragging) { rowDrag = null; return; }
        DropRow(e.GetPosition(LayerRows));
        e.Handled = true;
    }

    // The row gave the mouse to the list: that is the drag's own beginning
    private void LayerRowLost(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, LayerRows)) EndRowDrag();
    }

    // The drag past its threshold, at a point of the list. Public with DropRow for the tests, which have no mouse.
    public void DragRow(string key, Point at)
    {
        if (!session.CanEdit) return;
        if (!RowDragging)
        {
            rowDrag = (key, at, true);
            layerList.Hold(key);  // a row outside the selection goes alone
            hover = null;
            rowScroll = new(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, (_, _) => ScrollRows(), Dispatcher);
        }
        int? gap = RowGap(at);
        LayerMark.Visibility = gap is null ? Visibility.Collapsed : Visibility.Visible;
        if (gap is { } row)
        {
            double y = row * RowHeight - (LayerScroll?.VerticalOffset ?? 0);
            LayerMark.Visibility = y < 0 || y > LayerRows.ActualHeight ? Visibility.Collapsed : Visibility.Visible;
            LayerMark.Margin = new(0, Math.Max(0, y - 2), 0, 0);
        }
    }

    public void DropRow(Point at)
    {
        int? gap = RowDragging ? RowGap(at) : null;
        EndRowDrag();
        if (gap is { } row) layerList.Drop(row);
    }

    private void EndRowDrag()
    {
        rowDrag = null;
        rowScroll?.Stop();
        rowScroll = null;
        LayerMark.Visibility = Visibility.Collapsed;
        if (LayerRows.IsMouseCaptured) LayerRows.ReleaseMouseCapture();
    }

    // Every row is as high as the others
    // Pixel scrolling reports the full extent, including the DPI-rounded row heights.
    private double RowHeight => LayerRows.Items.Count == 0 ? 0 :
        (LayerScroll is { ScrollableHeight: > 0 } scroll ? scroll.ExtentHeight : LayerRows.ActualHeight) / LayerRows.Items.Count;
    private ScrollViewer? LayerScroll => LayerRows.Template.FindName("LayerScroll", LayerRows) as ScrollViewer;

    // The gap between the rows nearest to the point; none beside the list, where letting go changes nothing
    private int? RowGap(Point at) => RowHeight <= 0 || at.X < -24 || at.X > LayerRows.ActualWidth + 24 ? null
        : (int)Math.Clamp(Math.Round((at.Y + (LayerScroll?.VerticalOffset ?? 0)) / RowHeight), 0, LayerRows.Items.Count);

    private void ScrollRows()
    {
        if (rowDrag is not { Moved: true } drag || !LayerRows.IsMouseCaptured) return;
        if (LayerScroll is not { } scroll) return;
        if (ScrollAtEdge(scroll)) DragRow(drag.Key, Mouse.GetPosition(LayerRows));
    }

    // The nearer the mouse is to the edge, or the farther beyond it, the faster
    private static bool ScrollAtEdge(ScrollViewer scroll)
    {
        double y = Mouse.GetPosition(scroll).Y;
        const double edge = 24;
        double by = y < edge ? y - edge : y > scroll.ViewportHeight - edge ? y - scroll.ViewportHeight + edge : 0;
        if (by == 0) return false;
        scroll.ScrollToVerticalOffset(scroll.VerticalOffset + Math.Clamp(by / 2, -18, 18));
        scroll.UpdateLayout();
        return true;
    }

    private void SayLocked() => Say(Loc.Format("LockedTip", commands["LockLayer"].Hint));

    private void LayerLockClick(object sender, RoutedEventArgs e) => RowToggle(sender, e, layerList.ToggleLock);
    private void LayerHideClick(object sender, RoutedEventArgs e) => RowToggle(sender, e, layerList.ToggleHidden);

    private void RowToggle(object sender, RoutedEventArgs e, Action<string> toggle)
    {
        e.Handled = true;  // the row is not picked
        if (session.CanEdit && sender is FrameworkElement { DataContext: SideRow { Key: { } key } }) toggle(key);
    }
}

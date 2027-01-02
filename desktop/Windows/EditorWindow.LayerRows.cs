using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Core.Panels;

namespace Editor.Windows;

// The rows of the layer list under the mouse: dragged to another place in the stack (05-069), locked and hidden (05-071),
// one by one or several drawn over, and the head of a group (05-145)
public partial class EditorWindow
{
    private (PanelRow Row, Point From, bool Moved)? rowDrag;
    private (int Row, bool Hide)? pressedToggle;  // a lock or an eye held down
    private DispatcherTimer? rowScroll;  // while a drag is near the edge of a long list

    public bool RowDragging => rowDrag is { Moved: true } || layerList?.Swiping == true;

    private void LayerRowDown(object sender, MouseButtonEventArgs e)
    {
        rowDrag = null;
        pressedToggle = null;
        if (!session.CanEdit || e.OriginalSource is not DependencyObject at) return;
        // The nearest button: the lock and the eye have a click of their own, and so has a name being typed
        while (at is not null and not (Button or TextBox)) at = VisualTreeHelper.GetParent(at);
        if (at is not Button { DataContext: SideRow row } button) return;
        if (button.TemplatedParent is Button)
        {
            if (button.Name is "LockToggle" or "HideToggle") pressedToggle = (LayerRows.Items.IndexOf(row), button.Name == "HideToggle");
        }
        else if (row.Key is { } key && e.ClickCount == 2 && Keyboard.Modifiers == ModifierKeys.None && layerList.CanRename && session.IsSelected(key)) e.Handled = NameRow(LayerRows, key);
        else if (row.Row.Group is { } group && e.ClickCount == 2 && Keyboard.Modifiers == ModifierKeys.None && session.SelectedGroup == group) e.Handled = NameGroup(group);
        else rowDrag = (row.Row, e.GetPosition(LayerRows), false);
    }

    private void LayerRowMove(object sender, MouseEventArgs e)
    {
        if (pressedToggle is { } toggle)
        {
            if (e.LeftButton != MouseButtonState.Pressed) { EndRowDrag(); return; }
            var over = e.GetPosition(LayerRows);
            // On its own row it is still a click
            if (!layerList.Swiping && RowAt(over) == toggle.Row) return;
            if (!layerList.Swiping) LayerRows.CaptureMouse();
            SwipeRows(toggle.Row, toggle.Hide, over);
            e.Handled = true;
            return;
        }
        if (rowDrag is not { } drag) return;
        if (e.LeftButton != MouseButtonState.Pressed) { EndRowDrag(); return; }
        var at = e.GetPosition(LayerRows);
        if (!drag.Moved && (at - drag.From).Length < DragThreshold) return;
        if (!drag.Moved) LayerRows.CaptureMouse();  // from the row, so letting go is no click
        DragRow(drag.Row, at);
        e.Handled = true;
    }

    private void LayerRowUp(object sender, MouseButtonEventArgs e)
    {
        if (!RowDragging) { rowDrag = null; pressedToggle = null; return; }
        if (layerList.Swiping) EndSwipe();
        else DropRow(e.GetPosition(LayerRows));
        e.Handled = true;
    }

    // The row gave the mouse to the list: that is the drag's own beginning
    private void LayerRowLost(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, LayerRows)) EndRowDrag();
    }

    // The drag past its threshold, at a point of the list. Public with DropRow for the tests, which have no mouse.
    public void DragRow(string key, Point at) => DragRow(layerList.Rows().First(row => row.Key == key), at);

    public void DragRow(PanelRow dragged, Point at)
    {
        if (!session.CanEdit) return;
        if (!RowDragging)
        {
            rowDrag = (dragged, at, true);
            layerList.Hold(dragged);  // a row outside the selection goes alone
            hover = null;
            ScrollWhileHeld();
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

    private void ScrollWhileHeld() => rowScroll = new(TimeSpan.FromMilliseconds(30), DispatcherPriority.Input, (_, _) => ScrollRows(), Dispatcher);

    // The lock or the eye of a row held down and drawn to a point of the list. Public with EndSwipe for the tests.
    public void SwipeRows(int from, bool hide, Point at)
    {
        if (!session.CanEdit) return;
        if (!layerList.Swiping)
        {
            pressedToggle = (from, hide);
            layerList.BeginSwipe(from, hide);
            hover = null;
            ScrollWhileHeld();
        }
        layerList.SwipeTo(RowAt(at));
        ShowLayerRows();
    }

    public void EndSwipe()
    {
        layerList.EndSwipe(keep: true);
        EndRowDrag();
    }

    private void EndRowDrag()
    {
        if (layerList.Swiping)
        {
            layerList.EndSwipe(keep: false);
            ShowLayerRows();
        }
        pressedToggle = null;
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

    private int RowAt(Point at) => RowHeight <= 0 ? 0
        : (int)Math.Clamp(Math.Floor((at.Y + (LayerScroll?.VerticalOffset ?? 0)) / RowHeight), 0, LayerRows.Items.Count - 1);

    private void ScrollRows()
    {
        if (!RowDragging || !LayerRows.IsMouseCaptured || LayerScroll is not { } scroll || !ScrollAtEdge(scroll)) return;
        var at = Mouse.GetPosition(LayerRows);
        if (layerList.Swiping) SwipeRows(pressedToggle!.Value.Row, pressedToggle.Value.Hide, at);
        else if (rowDrag is { } drag) DragRow(drag.Row, at);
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

    // The twist of a group: in Logic too, where the list is as long
    private void GroupFoldClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is not FrameworkElement { DataContext: SideRow { Row.Group: { } group } }) return;
        layerList.Fold(group);
        ShowLayerRows();
    }

    private void RowToggle(object sender, RoutedEventArgs e, Action<PanelRow> toggle)
    {
        e.Handled = true;  // the row is not picked
        if (session.CanEdit && sender is FrameworkElement { DataContext: SideRow row }) toggle(row.Row);
    }
}

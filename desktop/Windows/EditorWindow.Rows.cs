using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Editor.Windows;

// The rows of both lists for the eye and the hand (05-134): a name typed over in its place, and the row of what was
// selected on the canvas brought into sight.
public partial class EditorWindow
{
    private SideRow? named;
    private string? seenRow;  // the layer whose row was brought into sight last

    private void ScreenRowDown(object sender, MouseButtonEventArgs e)
    {
        screenDrag = null;
        if (e.OriginalSource is not DependencyObject at) return;
        while (at is not null and not (Button or TextBox)) at = VisualTreeHelper.GetParent(at);
        if (at is not Button { DataContext: SideRow { Key: { } key } } || !screenList.CanRename(key)) return;
        if (e.ClickCount != 2 || Keyboard.Modifiers != ModifierKeys.None) { screenDrag = (key, e.GetPosition(ScreenRows), false); return; }
        if (session.ActiveScreen != key) session.ShowScreen(key);
        if (session.Selection is not null) session.Select(null);  // the name is then the screen's
        e.Handled = NameRow(ScreenRows, key);
    }

    // The field is the inspector's own (EditValue): Enter and leaving apply the name, Esc brings the former one back.
    // False: the row is not in sight, folded away or behind the other panel. Public for the tests.
    public bool NameRow(ItemsControl rows, string key) => NameRow(rows, IndexOf(rows, key));

    // The head of a group in the layer list (05-145)
    public bool NameGroup(string group) => NameRow(LayerRows, LayerRows.Items.Cast<SideRow>().ToList().FindIndex(row => row.Row.Group == group));

    private bool NameRow(ItemsControl rows, int index)
    {
        if (!rows.IsVisible || index < 0) return false;
        fields.Finish();
        if (rows == LayerRows) SeeRow(index);
        rows.UpdateLayout();
        EndNaming();
        named = (SideRow)rows.Items[index];
        named.Naming = true;
        rows.UpdateLayout();
        if (NameBox(rows, index) is not { } box)
        {
            EndNaming();
            return false;
        }
        box.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        if (box.Focus())
        {
            // FieldEditor hooks focus loss during Focus. Let it read the name before removing the editor.
            box.LostKeyboardFocus += NameLeft;
            return true;
        }
        EndNaming();
        return false;
    }

    private static int IndexOf(ItemsControl rows, string key)
    {
        for (int i = 0; i < rows.Items.Count; i++)
            if (((SideRow)rows.Items[i]).Key == key) return i;
        return -1;
    }

    private static TextBox? NameBox(ItemsControl rows, int index) =>
        rows.ItemContainerGenerator.ContainerFromIndex(index) is { } row && VisualTreeHelper.GetChildrenCount(row) > 0 &&
        VisualTreeHelper.GetChild(row, 0) is Button button &&
        button.Template.FindName("NameEditor", button) is ContentPresenter editor
            ? editor.ContentTemplate?.FindName("NameBox", editor) as TextBox : null;

    private void NameLeft(object sender, KeyboardFocusChangedEventArgs e)
    {
        ((TextBox)sender).LostKeyboardFocus -= NameLeft;
        EndNaming();
    }

    private void EndNaming()
    {
        if (named is not { } row) return;
        named = null;
        row.Naming = false;
    }

    // ---------- In sight ----------

    // After the layout: another screen has just given the list its rows. A row under the mouse was chosen there and stays.
    private void SeePickedRow()
    {
        if (session.Selection == seenRow || !LayerRows.IsVisible) return;  // a list that is away catches up when it is back
        seenRow = session.Selection;
        if (seenRow is null || LayerRows.IsMouseOver || RowDragging) return;
        if (LayerScroll is { ScrollableHeight: > 0 } && IndexOf(LayerRows, seenRow) is >= 0 and var live)
        {
            SeeRow(live);
            return;
        }
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (session.Selection is { } key && key == seenRow && LayerRows.IsVisible && layerList.RowOf(key) is >= 0 and var index) SeeRow(index);
        });
    }

    // A row out of sight comes to the middle, with its neighbours; a row in sight leaves the list where it is
    private void SeeRow(int index)
    {
        if (LayerScroll is not { ScrollableHeight: > 0 } scroll) return;
        double top = index * RowHeight, offset = scroll.VerticalOffset;
        if (top >= offset - 1 && top + RowHeight <= offset + scroll.ViewportHeight + 1) return;
        scroll.ScrollToVerticalOffset(top - (scroll.ViewportHeight - RowHeight) / 2);
    }
}

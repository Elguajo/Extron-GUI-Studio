using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using Extron.Studio.Canvas;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

public partial class EditorWindow
{
    private sealed record FieldEdit(TextBox Box, EditorSession Session, string Key, string Field, string Original, bool Screen);
    private FieldEdit? fieldEdit;
    private (string Kind, Point From)? controlToolDrag;
    private const string ControlDragFormat = "Extron.Studio.ControlKind";

    private void ControlToolDown(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit) return;
        foreach (var (kind, tool) in new[] { ("button", ButtonTool), ("label", LabelTool), ("shape", ShapeTool), ("slider", SliderTool) })
            if (tool.IsMouseOver) { controlToolDrag = (kind, e.GetPosition(this)); return; }
    }

    private void ControlToolMove(object sender, MouseEventArgs e)
    {
        if (controlToolDrag is not { } drag || e.LeftButton != MouseButtonState.Pressed) return;
        if ((e.GetPosition(this) - drag.From).Length < DragThreshold) return;
        controlToolDrag = null;
        DragDrop.DoDragDrop(DesignTools, new DataObject(ControlDragFormat, drag.Kind), DragDropEffects.Copy);
        MoveTool.IsChecked = true;
        e.Handled = true;
    }

    private void ControlToolUp(object sender, MouseButtonEventArgs e) => controlToolDrag = null;

    private void ControlDragOver(object sender, DragEventArgs e)
    {
        var at = e.GetPosition(Surface);
        e.Effects = session.CanEdit && e.Data.GetDataPresent(ControlDragFormat) && SceneLayout.Hit(session, camera, at.X, at.Y) is not null
            ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void ControlDrop(object sender, DragEventArgs e)
    {
        var at = e.GetPosition(Surface);
        if (session.CanEdit && e.Data.GetData(ControlDragFormat) is string kind && kind is "button" or "label" or "shape" or "slider" &&
            SceneLayout.Hit(session, camera, at.X, at.Y) is { } hit)
        {
            if (session.ActiveScreen != hit.Screen.Key) session.ShowScreen(hit.Screen.Key);
            var from = new Point(hit.X, hit.Y);
            session.AddLayer(kind, PlacementRect(kind, from, from, true));
            e.Effects = DragDropEffects.Copy;
        }
        else e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void FieldFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is not TextBox { Tag: string field } box || !session.CanEdit) return;
        fieldEdit = new(box, session, session.Selection ?? session.ActiveScreen, field, box.Text, session.Selection is null);
        box.SelectAll();
    }

    private void FieldLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (fieldEdit is not { } edit || !ReferenceEquals(edit.Box, sender)) return;
        fieldEdit = null;
        if (!updating) ApplyField(edit);
    }

    private void FieldKeyDown(object sender, KeyEventArgs e)
    {
        if (fieldEdit is not { } edit || !ReferenceEquals(edit.Box, sender)) return;
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        fieldEdit = null;
        if (e.Key == Key.Enter) ApplyField(edit); else edit.Box.Text = edit.Original;
        Surface.Focus();
        e.Handled = true;
    }

    private void ApplyField(FieldEdit edit)
    {
        if (edit.Session != session || !session.CanEdit || edit.Original == edit.Box.Text) return;
        try { session.EditProperty(edit.Key, edit.Field, edit.Box.Text, edit.Screen); }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.InvalidDataException)
        {
            edit.Box.Text = edit.Original;
            MessageBox.Show(this, ex.Message, Loc.T("InvalidProperty"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private ContextMenu Menu(FrameworkElement anchor)
    {
        return new ContextMenu
        {
            PlacementTarget = anchor, Placement = PlacementMode.Bottom,
            Style = (Style)FindResource("ActionMenu")
        };
    }

    private void Item(ContextMenu menu, string name, Action action, bool enabled = true)
    {
        var item = new MenuItem { Header = name, IsEnabled = enabled, Style = (Style)FindResource("ActionMenuItem") };
        item.Click += (_, _) => action();
        menu.Items.Add(item);
    }

    private void ScreensMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || !session.CanEdit) return;
        var menu = Menu(element);
        Item(menu, Loc.T("NewPage"), () => AddScreen(false));
        Item(menu, Loc.T("NewPopup"), () => AddScreen(true));
        menu.IsOpen = true;
    }

    private void AddScreen(bool popup)
    {
        if (popup) popupsOpen = true;
        session.AddScreen(popup);
        FocusScreen();
    }

    private void ControlsMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || !session.CanEdit) return;
        var menu = Menu(element);
        foreach (var (kind, tool) in new[] { ("button", ButtonTool), ("label", LabelTool), ("shape", ShapeTool), ("slider", SliderTool) })
            Item(menu, Loc.T("Kind." + kind), () => tool.IsChecked = true);
        menu.IsOpen = true;
    }

    private void PanelMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || !session.CanEdit) return;
        var menu = Menu(element);
        Item(menu, Loc.T("MakeStartPage"), session.SetStartPage, session.Screen(session.ActiveScreen).Kind == ScreenKind.Page &&
            session.ActiveScreen != (session.StartPage ?? session.Screens[0].Key));
        Item(menu, Loc.T(session.Screens.Any(s => s.Kind == ScreenKind.Offline) ? "DisableOffline" : "EnableOffline"), session.ToggleOfflinePage);
        menu.IsOpen = true;
    }

    private void ScreenMenu(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit || sender is not FrameworkElement { DataContext: SideRow { Key: { } key } } element) return;
        session.ShowScreen(key);
        FocusScreen();
        var menu = Menu(this);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, Loc.T("MakeStartPage"), session.SetStartPage, session.Screen(key).Kind == ScreenKind.Page && key != (session.StartPage ?? session.Screens[0].Key));
        Item(menu, Loc.T("RenameAction"), () => { PropsTitle.Focus(); PropsTitle.SelectAll(); }, session.Screen(key).Kind != ScreenKind.Offline);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void LayerMenu(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit || sender is not FrameworkElement { DataContext: SideRow { Key: { } key } } element) return;
        if (!session.IsSelected(key)) session.Select(key);  // a row of the selection opens the menu for all of it
        var menu = Menu(this);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, Loc.T("RenameAction"), () => { PropsTitle.Focus(); PropsTitle.SelectAll(); }, session.Selected.Count == 1);
        Item(menu, Loc.T("DuplicateAction"), session.DuplicateSelection);
        Item(menu, Loc.T("BringForward"), () => session.ReorderSelection(true), session.CanReorder(true));
        Item(menu, Loc.T("SendBackward"), () => session.ReorderSelection(false), session.CanReorder(false));
        Item(menu, Loc.T("DeleteAction"), session.DeleteSelection);
        menu.IsOpen = true;
        e.Handled = true;
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

public partial class EditorWindow
{
    // The box typed into, and whose card it belongs to: opening another project replaces the model
    private sealed record OpenField(TextBox Box, InspectorModel Card, FieldEdit Edit);
    private OpenField? openField;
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
        if (sender is not TextBox { Tag: string field } box || inspector.Begin(field, box.Text) is not { } edit) return;
        openField = new(box, inspector, edit);
        box.SelectAll();
    }

    private void FieldLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (openField is not { } field || !ReferenceEquals(field.Box, sender)) return;
        openField = null;
        if (!updating) ApplyField(field);
    }

    private void FieldKeyDown(object sender, KeyEventArgs e)
    {
        if (openField is not { } field || !ReferenceEquals(field.Box, sender)) return;
        if (e.Key is not (Key.Enter or Key.Escape)) return;
        openField = null;
        if (e.Key == Key.Enter) ApplyField(field); else field.Box.Text = field.Edit.Original;
        Surface.Focus();
        e.Handled = true;
    }

    private void ApplyField(OpenField field)
    {
        if (field.Card != inspector) return;
        try { inspector.Apply(field.Edit, field.Box.Text); }
        catch (Exception ex) when (ex is InvalidOperationException or System.IO.InvalidDataException)
        {
            field.Box.Text = field.Edit.Original;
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
        screenList.Add(popup);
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
        Item(menu, Loc.T("MakeStartPage"), session.SetStartPage, screenList.CanStart(session.ActiveScreen));
        Item(menu, Loc.T(screenList.OfflineOn ? "DisableOffline" : "EnableOffline"), session.ToggleOfflinePage);
        menu.IsOpen = true;
    }

    private void ScreenMenu(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit || sender is not FrameworkElement { DataContext: SideRow { Key: { } key } } element) return;
        session.ShowScreen(key);
        FocusScreen();
        var menu = Menu(this);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, Loc.T("MakeStartPage"), session.SetStartPage, screenList.CanStart(key));
        Item(menu, Loc.T("RenameAction"), () => { PropsTitle.Focus(); PropsTitle.SelectAll(); }, screenList.CanRename(key));
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void LayerMenu(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit || sender is not FrameworkElement { DataContext: SideRow { Key: { } key } } element) return;
        layerList.Hold(key);
        var menu = Menu(this);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, Loc.T("RenameAction"), () => { PropsTitle.Focus(); PropsTitle.SelectAll(); }, layerList.CanRename);
        Item(menu, Loc.T("DuplicateAction"), session.DuplicateSelection);
        Item(menu, Loc.T("BringForward"), () => session.ReorderSelection(true), session.CanReorder(true));
        Item(menu, Loc.T("SendBackward"), () => session.ReorderSelection(false), session.CanReorder(false));
        Item(menu, Loc.T("DeleteAction"), session.DeleteSelection);
        menu.IsOpen = true;
        e.Handled = true;
    }
}

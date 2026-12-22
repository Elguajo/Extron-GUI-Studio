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
    // What the window knows of each kind in Core's ControlCatalog: its tool in the bottom bar, the key that chooses it
    // and the icon the tool and the layer's row share. The fields of the right card are Inspector's.
    private sealed record ControlTool(string Kind, RadioButton Tool, Key Key, string Icon);
    private ControlTool[] controlTools = [];
    private (string Kind, Point From)? controlToolDrag;

    private void SetupControlTools()
    {
        controlTools =
        [
            new("button", ButtonTool, Key.B, "IconButton"), new("label", LabelTool, Key.T, "IconLabel"),
            new("shape", ShapeTool, Key.R, "IconShape"), new("slider", SliderTool, Key.S, "IconSlider")
        ];
        foreach (var control in controlTools) control.Tool.Tag = Glyph(control.Icon);
    }
    private const string ControlDragFormat = "Extron.Studio.ControlKind";

    private void ControlToolDown(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit) return;
        if (controlTools.FirstOrDefault(item => item.Tool.IsMouseOver) is { } control) controlToolDrag = (control.Kind, e.GetPosition(this));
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
        if (session.CanEdit && e.Data.GetData(ControlDragFormat) is string kind && ControlCatalog.Find(kind) is not null &&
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

    // Let focus select the entire value on the first click. Subsequent clicks can place the caret.
    private void FieldMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox { Tag: string, IsKeyboardFocusWithin: false, IsReadOnly: false } box) return;
        e.Handled = true;
        box.Focus();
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
        foreach (var control in controlTools) Item(menu, Loc.T("Kind." + control.Kind), () => control.Tool.IsChecked = true);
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
        foreach (var align in Enum.GetValues<LayerAlign>()) Item(menu, Loc.T("Align" + align), () => Align(align), session.CanAlign);
        foreach (var axis in Enum.GetValues<LayerAxis>()) Item(menu, Loc.T("Space" + axis), () => Space(axis), session.CanSpace);
        Item(menu, Loc.T("DeleteAction"), session.DeleteSelection);
        menu.IsOpen = true;
        e.Handled = true;
    }
}

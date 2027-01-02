using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using Editor.Canvas;
using Editor.Core.Model;

namespace Editor.Windows;

public partial class EditorWindow
{
    private (string Kind, Point From)? controlToolDrag;
    private const string ControlDragFormat = "Editor.ControlKind";

    private void ControlToolDown(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit) return;
        if (ControlCatalog.All.FirstOrDefault(kind => toolButtons[kind.Key].IsMouseOver) is { } control) controlToolDrag = (control.Key, e.GetPosition(this));
    }

    private void ControlToolMove(object sender, MouseEventArgs e)
    {
        if (controlToolDrag is not { } drag || e.LeftButton != MouseButtonState.Pressed) return;
        if ((e.GetPosition(this) - drag.From).Length < DragThreshold) return;
        controlToolDrag = null;
        DragDrop.DoDragDrop(DesignTools, new DataObject(ControlDragFormat, drag.Kind), DragDropEffects.Copy);
        ChooseTool(ToolChoice.Move);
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

    private void Item(ContextMenu menu, string command)
    {
        var item = CommandOf(command);
        Item(menu, item.Label, () => item.Run(), item.Can);
    }

    private void ScreensMenuClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement element || !session.CanEdit) return;
        var menu = Menu(element);
        Item(menu, "NewPage");
        Item(menu, "NewPopup");
        menu.IsOpen = true;
    }

    private void AddScreen(bool popup)
    {
        screenList.Add(popup);
        FocusScreen();
    }

    private void DuplicateScreen()
    {
        session.DuplicateScreen(session.ActiveScreen);
        FocusScreen();
    }

    // Links from other screens go too, and those are out of sight: the line below counts them and names the way back
    private void DeleteScreen()
    {
        string name = session.Screen(session.ActiveScreen).Name;
        int links = session.DeleteScreen(session.ActiveScreen);
        FocusScreen();
        Say(Loc.Format(links == 0 ? "ScreenDeleted" : "ScreenDeletedLinks", name, links, commands["Undo"].Keys), 6);
    }

    private void PanelMenuClick(object sender, RoutedEventArgs e)
    {
        if (session.CanEdit) PanelMenu().IsOpen = true;
    }

    // Over the model in the status bar. Public for the tests.
    public ContextMenu PanelMenu()
    {
        var menu = Menu(PanelButton);
        menu.Placement = PlacementMode.Top;
        Item(menu, "MakeStartPage");
        // Also in a program that makes none, for a project that came with one
        if (session.Document.SpecialName is { } special) Item(menu, Loc.Format(screenList.SpecialOn ? "DisableSpecial" : "EnableSpecial", special), session.ToggleSpecialScreen);
        return menu;
    }

    private void ScreenMenu(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit || sender is not FrameworkElement { DataContext: SideRow { Key: { } key } } element) return;
        session.ShowScreen(key);
        FocusScreen();
        var menu = Menu(this);
        menu.Placement = PlacementMode.MousePoint;
        Item(menu, "RenameScreen");
        Item(menu, "DuplicateScreen");
        Item(menu, "MakeStartPage");
        Item(menu, "DeleteScreen");
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void LayerMenu(object sender, MouseButtonEventArgs e)
    {
        if (!session.CanEdit || sender is not FrameworkElement { DataContext: SideRow row }) return;
        layerList.Hold(row.Row);
        var menu = Menu(this);
        menu.Placement = PlacementMode.MousePoint;
        if (row.Key is not null) Item(menu, "EditText");
        Item(menu, "RenameLayer");
        if (row.Key is null) Item(menu, "UngroupLayers");
        Item(menu, "LockLayer");
        Item(menu, "HideLayer");
        Item(menu, "DuplicateAction");
        Item(menu, "DeleteAction");
        menu.IsOpen = true;
        e.Handled = true;
    }
}

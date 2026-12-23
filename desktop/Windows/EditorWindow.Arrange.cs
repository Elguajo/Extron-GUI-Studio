using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

// The vertical toolbar (05-014, 05-046), as Illustrator's: the user fills it and takes tools off, "…" opens the list
// (EditorWindow.Customize.cs); what stands on it is in Core/Panels/Toolbar.cs. A group shows one command, holding it (or a
// right click) lists the others, Alt+click shows the next one. A command runs at once, there is no mode to leave. Docked
// (05-041) it is a part of the window's frame: a flat column the whole height, beside the side panels at either edge.
// Dragged off by its head it is a card with a shadow over the canvas.
public partial class EditorWindow
{
    private sealed class ArrangeGroup(string name, params Command[] commands)
    {
        public string Name => name;
        public Command[] Commands => commands;
        public Command Shown { get; set; } = commands[0];
    }
    private sealed record ArrangeDrag(PanelLayout Before, Point From, Point Offset)
    {
        public bool Moved { get; set; }
        public DockSide? Zone { get; set; }
    }

    private Dictionary<string, ArrangeGroup> arrangeGroups = [];
    private readonly DispatcherTimer arrangeHold = new() { Interval = TimeSpan.FromMilliseconds(280) };
    private (Button Button, ArrangeGroup Group)? heldTool;
    private ArrangeDrag? arrangeDrag;
    private string? toolsMade;  // what its buttons were made for

    private IReadOnlyList<string> ToolItems => Toolbar.Items(settings.Toolbar, id => commands.ContainsKey(id));

    // Public for the tests: a tool's button, null when it is not there
    public Button? ToolOf(string item) => ArrangeTools.Children.OfType<Button>().FirstOrDefault(button => ItemAt(button) == item);

    private void SetupArrange()
    {
        ArrangeGroup Group(string name, params string[] ids) => new(name, [.. ids.Select(CommandOf)]);
        arrangeGroups = new[]
        {
            Group("GroupAlignX", "AlignLeft", "AlignHorizontalCenter", "AlignRight"),
            Group("GroupAlignY", "AlignTop", "AlignVerticalCenter", "AlignBottom"),
            Group("GroupSpace", "SpaceHorizontal", "SpaceVertical"),
            Group("GroupOrder", "BringToFront", "BringForward", "SendBackward", "SendToBack")
        }.ToDictionary(group => group.Name);
        // The list takes the mouse from the button, so letting go over the button runs nothing and letting go over a
        // command runs it: press, slide, release, as in Illustrator.
        arrangeHold.Tick += (_, _) =>
        {
            arrangeHold.Stop();
            if (heldTool is { Button.IsPressed: true } held) { held.Button.ReleaseMouseCapture(); OpenArrange(held.Button, held.Group); }
        };
        ArrangeMore.Click += (_, _) => CustomizeTools(!ArrangingTools);
        ArrangeMore.MouseRightButtonUp += (_, e) => { e.Handled = true; ArrangeHeadMenu().IsOpen = true; };

        ArrangeGripThumb.DragStarted += (_, _) => StartArrange(Mouse.GetPosition(Workspace));
        ArrangeGripThumb.DragDelta += (_, _) => DragArrange(Mouse.GetPosition(Workspace));
        ArrangeGripThumb.DragCompleted += (_, e) => EndArrange(e.Canceled);
        ArrangeGripThumb.PreviewMouseDoubleClick += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left) return;
            e.Handled = true;
            SetArrange(LayoutOf(ArrangeBar) with { X = null, Y = null, Wide = false });
        };
        ArrangeGripThumb.MouseRightButtonUp += (_, e) => { e.Handled = true; ArrangeHeadMenu().IsOpen = true; };
        Workspace.SizeChanged += (_, _) => PlaceArrange();
        ArrangeBar.SizeChanged += (_, _) => { PlaceArrange(); if (fitted && arrangeDrag is null) Fit(); };
        ApplyArrange();
    }

    private ContextMenu ArrangeMenu(Button anchor) => new()
    {
        Style = (Style)FindResource("ActionMenu"), PlacementTarget = anchor, Placement = PlacementMode.Right,
        HorizontalOffset = 10, VerticalOffset = -5
    };

    // ---------- The tools ----------

    // Made again when what stands on it changes. While it is filled a button is taken by the mouse instead of running its
    // command.
    private void MakeTools(IReadOnlyList<string> items)
    {
        bool wide = LayoutOf(ArrangeBar).Wide;
        string made = $"{ArrangingTools} {wide} {string.Join(' ', items)}";
        if (made == toolsMade) return;
        toolsMade = made;
        ArrangeTools.Children.Clear();
        var menus = mainMenu.All().ToLookup(entry => entry.Command.Id, entry => entry.Path);
        string MenuOf(string item) => menus[ControlBar.CommandOf(item) ?? arrangeGroups[item].Commands[0].Id].First();
        for (int i = 0; i < items.Count; i++)
        {
            // Tools of one menu stand together, a line parts them from the next. Two columns fill row by row; a line would
            // leave half of a row empty
            if (i > 0 && !wide && MenuOf(items[i]) != MenuOf(items[i - 1]))
                ArrangeTools.Children.Add(new Border { Width = 32, Height = 1, Margin = new Thickness(1, 7, 1, 7), Background = (Brush)FindResource("Line") });
            ArrangeTools.Children.Add(MakeTool(items[i]));
        }
        MoreLine.Visibility = items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private Button MakeTool(string item)
    {
        var button = new Button { Style = (Style)FindResource("ArrangeTool"), DataContext = item };
        AutomationProperties.SetAutomationId(button, item);
        var group = arrangeGroups.GetValueOrDefault(item);
        if (group is not null) button.ContextMenu = ArrangeMenu(button);  // the corner says there is more under it
        if (ArrangingTools)
        {
            button.Focusable = true;
            button.Cursor = Cursors.SizeAll;
            button.ContextMenuOpening += (_, e) => e.Handled = true;
            Draggable(button, item, placed: true);
        }
        else if (group is not null)
        {
            button.ContextMenuOpening += (_, e) => { e.Handled = true; OpenArrange(button, group); };
            button.PreviewMouseLeftButtonDown += (_, _) => { heldTool = (button, group); arrangeHold.Start(); };
            button.LostMouseCapture += (_, _) => arrangeHold.Stop();
            button.Click += (_, _) => PressArrange(group.Name, Keyboard.Modifiers);
        }
        else button.Click += (_, _) => RunFromMenu(commands[ControlBar.CommandOf(item)!]);
        return button;
    }

    private void ShowTool(Button button)
    {
        string item = ItemAt(button);
        var group = arrangeGroups.GetValueOrDefault(item);
        var command = group?.Shown ?? commands[ControlBar.CommandOf(item)!];
        button.Tag = Glyph(group is null ? IconOf(item) : "Icon" + command.Id);
        if (ArrangingTools)
        {
            button.IsEnabled = true;
            button.ClearValue(BackgroundProperty);
            Tell(button, LabelOf(item));
            button.ToolTip = Loc.Format("BarTakeOff", LabelOf(item));
            return;
        }
        button.IsEnabled = group is null ? command.Can : group.Commands.Any(one => one.Can);
        if (command.On?.Invoke() == true) button.Background = (Brush)FindResource("Panel3"); else button.ClearValue(BackgroundProperty);
        bool said = group is null || button.IsEnabled || (item == "GroupOrder" && session.Selection is not null);
        button.ToolTip = said ? command.Label : command.Text + " · " + Loc.T(item == "GroupSpace" ? "NeedsThree" : "NeedsLayer");
        AutomationProperties.SetName(button, command.Text);
    }

    // What a click on a group's button does; public with the group's name for the tests, which have no Alt key.
    public void PressArrange(string name, ModifierKeys modifiers)
    {
        var group = arrangeGroups[name];
        if (modifiers == ModifierKeys.Alt)
        {
            group.Shown = group.Commands[(Array.IndexOf(group.Commands, group.Shown) + 1) % group.Commands.Length];
            ShowArrange();
        }
        else group.Shown.Run();
    }

    public void OpenArrange(string name)
    {
        if (ToolOf(name) is { } button) OpenArrange(button, arrangeGroups[name]);
    }

    private void OpenArrange(Button button, ArrangeGroup group)
    {
        var menu = button.ContextMenu!;
        // Over the canvas, not over the panel the column stands beside
        bool toLeft = !ArrangeFree && ArrangeSide == DockSide.Right;
        (menu.Placement, menu.HorizontalOffset) = toLeft ? (PlacementMode.Left, -10) : (PlacementMode.Right, 10);
        menu.Items.Clear();
        menu.Items.Add(new MenuItem { Header = Loc.T(group.Name), Style = (Style)FindResource("ArrangeHead") });
        foreach (var command in group.Commands)
        {
            var item = new MenuItem
            {
                Header = command.Text, InputGestureText = command.Keys, Style = (Style)FindResource("ArrangeItem"), IsEnabled = command.Can,
                Icon = new System.Windows.Shapes.Path
                {
                    Style = (Style)FindResource("Icon"), Data = Glyph("Icon" + command.Id),
                    Stroke = command == group.Shown ? (Brush)FindResource("Accent") : new SolidColorBrush(Color.FromRgb(0xC9, 0xCA, 0xD0))
                }
            };
            item.Click += (_, _) => { group.Shown = command; ShowArrange(); command.Run(); };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    // The mode, the selection, the language or what stands on it changed
    private void ShowArrange()
    {
        ArrangeBar.Visibility = session.CanEdit && !canvasOnly && !LayoutOf(ArrangeBar).Hidden ? Visibility.Visible : Visibility.Collapsed;
        ShowFieldMargin();
        if (ArrangingTools) ShowFilling(toolFilling); else MakeTools(ToolItems);
        foreach (var button in ArrangeTools.Children.OfType<Button>()) ShowTool(button);
    }

    // The same as at a side panel's head, then what is its own
    public ContextMenu ArrangeHeadMenu()
    {
        var menu = Menu(ArrangeBar);
        menu.Placement = PlacementMode.MousePoint;
        bool wide = LayoutOf(ArrangeBar).Wide;
        Item(menu, Loc.T("DetachPanel"), () => DetachArrange(true), !ArrangeFree);
        Item(menu, Loc.T("DockLeft"), () => DetachArrange(false, DockSide.Left), ArrangeFree || ArrangeSide != DockSide.Left);
        Item(menu, Loc.T("DockRight"), () => DetachArrange(false, DockSide.Right), ArrangeFree || ArrangeSide != DockSide.Right);
        Item(menu, Loc.T(wide ? "OneColumn" : "TwoColumns"), () => SetArrange(LayoutOf(ArrangeBar) with { Wide = !wide }));
        Item(menu, Loc.T("CustomizeTools"), () => CustomizeTools(true), !ArrangingTools);
        return menu;
    }

    // Where the canvas' focus line goes: around what no docked panel covers
    private void ShowFieldMargin()
    {
        double Seen(DockSide side) => 1 + Docked(side) + (ArrangeBar.Visibility == Visibility.Visible ? ArrangeInset(side) : 0);
        Resources["FieldMargin"] = new Thickness(Seen(DockSide.Left), 1, Seen(DockSide.Right), 1);
    }

    private void SetArrange(PanelLayout layout)
    {
        var (old, corner) = (LayoutOf(ArrangeBar), ArrangeBar.Margin);
        settings.Panels[ArrangeBar.Name] = layout;
        if (layout.Hidden && ArrangingTools) Customize(false);
        ApplyArrange();
        ShowArrange();
        // Only the size changed: a free place is a fraction of the travel, so it is taken again for the same corner
        if (layout.X is not null && (old.X, old.Y, old.Hidden) == (layout.X, layout.Y, layout.Hidden))
        {
            Workspace.UpdateLayout();
            MoveArrange(corner.Left, corner.Top);
        }
        settings.Save();
        if (fitted) Fit();
    }

    private void ApplyArrange()
    {
        bool wide = LayoutOf(ArrangeBar).Wide;
        ArrangeTools.Width = wide ? 68 : 34;
        ArrangeGripThumb.Tag = wide ? "wide" : null;
        PlaceArrange();
    }

    private bool ArrangeFree => LayoutOf(ArrangeBar).X is not null;
    private DockSide ArrangeSide => LayoutOf(ArrangeBar).Side ?? DockSide.Left;

    // What the docked column takes from a side of the field. The same in Logic, where it is hidden: the view must not
    // jump with the mode.
    private double ArrangeInset(DockSide side) => !ArrangeFree && ArrangeSide == side && !LayoutOf(ArrangeBar).Hidden && !canvasOnly ? ArrangeColumn : 0;

    // The tools, 4 at each side and the line
    private double ArrangeColumn => ArrangeTools.Width + 9;

    // Public for the tests, as the side panels' drag (EditorWindow.Sides.cs). Points are in the workspace.
    public void StartArrange(Point at) =>
        arrangeDrag = new(LayoutOf(ArrangeBar), at, at - (Vector)ArrangeBar.TranslatePoint(new Point(), Workspace));

    public void DragArrange(Point at)
    {
        if (arrangeDrag is not { } drag) return;
        if (!drag.Moved && (at - drag.From).Length < DragThreshold) return;
        drag.Moved = true;
        MoveArrange(at.X - drag.Offset.X, at.Y - drag.Offset.Y);
        drag.Zone = SideDock.Zone(at.X, Workspace.ActualWidth, Docked(DockSide.Left), Docked(DockSide.Right));
        ShowDockZone(drag.Zone, ArrangeColumn, drag.Zone is { } side ? Docked(side) : 0);
    }

    // A click on the head, without a drag, turns between one and two columns. cancel: Windows took the mouse away.
    public void EndArrange(bool cancel = false)
    {
        if (arrangeDrag is not { } drag) return;
        arrangeDrag = null;
        ShowDockZone(null, 0, 0);
        if (drag.Moved)
            SetArrange(cancel ? drag.Before : drag.Zone is { } side ? drag.Before with { X = null, Y = null, Side = side } : LayoutOf(ArrangeBar));
        else if (!cancel) SetArrange(drag.Before with { Wide = !drag.Before.Wide });
    }

    // Off its side or back to it, or to the side given: the menus' way, without a mouse
    public void DetachArrange(bool detach, DockSide? side = null)
    {
        ShowCanvasOnly(false);
        var to = side ?? ArrangeSide;
        var layout = LayoutOf(ArrangeBar) with { Hidden = false };
        if (!detach) { SetArrange(layout with { X = null, Y = null, Side = to }); return; }
        SetArrange(layout);
        MoveArrange(to == DockSide.Left ? Docked(to) + SideDock.Reach : Workspace.ActualWidth - Docked(to) - ArrangeColumn - SideDock.Reach, SideDock.Reach);
        SetArrange(LayoutOf(ArrangeBar));
    }

    // Free over the canvas with its corner there. The place is a fraction of the travel, as the modes bar's.
    public void MoveArrange(double x, double y)
    {
        // Docked it is as tall as the window: the travel is known once it is a card
        if (!ArrangeFree)
        {
            settings.Panels[ArrangeBar.Name] = LayoutOf(ArrangeBar) with { X = 0, Y = 0 };
            PlaceArrange();
            Workspace.UpdateLayout();
        }
        double Part(double at, double room, double size) => Math.Clamp((at - 8) / Math.Max(1, room - size - 16), 0, 1);
        settings.Panels[ArrangeBar.Name] = LayoutOf(ArrangeBar) with
        {
            X = Part(x, Workspace.ActualWidth, ArrangeBar.ActualWidth), Y = Part(y, Workspace.ActualHeight, ArrangeBar.ActualHeight)
        };
        PlaceArrange();
    }

    private void PlaceArrange()
    {
        ShowFieldMargin();
        ArrangeBar.Flat = !ArrangeFree;
        ArrangeBar.Background = (Brush)FindResource("Panel");
        Panel.SetZIndex(ArrangeBar, arrangeDrag is { Moved: true } ? 2 : ArrangeFree ? 1 : 0);
        // More tools than the window is tall: the wheel moves them, the head and "…" stay (68: the two and the line)
        ArrangeRoom.MaxHeight = Math.Max(34, Workspace.ActualHeight - 68 - (ArrangeFree ? 16 : 0));
        if (LayoutOf(ArrangeBar) is { X: { } x } layout)
        {
            double At(double part, double room, double size) => Math.Round(8 + Math.Clamp(part, 0, 1) * Math.Max(0, room - size - 16));
            foreach (var property in new[] { BorderThicknessProperty, Border.CornerRadiusProperty }) ArrangeBar.ClearValue(property);
            (ArrangeBar.HorizontalAlignment, ArrangeBar.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
            ArrangeBar.Margin = new(At(x, Workspace.ActualWidth, ArrangeBar.ActualWidth), At(layout.Y ?? 0, Workspace.ActualHeight, ArrangeBar.ActualHeight), 0, 0);
        }
        else
        {
            bool left = ArrangeSide == DockSide.Left;
            double edge = Docked(ArrangeSide);
            ArrangeBar.CornerRadius = default;
            ArrangeBar.BorderThickness = new(left ? 0 : 1, 0, left ? 1 : 0, 0);
            (ArrangeBar.HorizontalAlignment, ArrangeBar.VerticalAlignment) = (left ? HorizontalAlignment.Left : HorizontalAlignment.Right, VerticalAlignment.Stretch);
            ArrangeBar.Margin = new(left ? edge : 0, 0, left ? 0 : edge, 0);
        }
        PlaceCustomize();
    }
}

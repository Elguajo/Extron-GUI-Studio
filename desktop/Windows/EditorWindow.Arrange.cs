using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The arrange panel (05-014, docs/history/05-014-tools-panel.md). Its groups work as Illustrator's toolbar groups: the
// button shows one command, holding it (or a right click) lists the others, Alt+click shows the next one. A command
// runs at once, there is no mode to leave. The panel is attached to the left panel's edge at any height and follows it
// when it folds; dragged away it stays free where it was let go.
public partial class EditorWindow
{
    private sealed class ArrangeGroup(string name, Button button, params Command[] commands)
    {
        public string Name => name;
        public Button Button => button;
        public Command[] Commands => commands;
        public Command Shown { get; set; } = commands[0];
    }
    private ArrangeGroup[] arrangeGroups = [];
    private readonly DispatcherTimer arrangeHold = new() { Interval = TimeSpan.FromMilliseconds(280) };
    private const double Edge = 12, Attached = 8, AttachWithin = 24;

    private void SetupArrange()
    {
        ArrangeGroup Group(string name, Button button, params string[] ids) => new(name, button, [.. ids.Select(CommandOf)]);
        arrangeGroups =
        [
            Group("GroupAlignX", AlignXTool, "AlignLeft", "AlignHorizontalCenter", "AlignRight"),
            Group("GroupAlignY", AlignYTool, "AlignTop", "AlignVerticalCenter", "AlignBottom"),
            Group("GroupSpace", SpaceTool, "SpaceHorizontal", "SpaceVertical"),
            Group("GroupOrder", OrderTool, "BringToFront", "BringForward", "SendBackward", "SendToBack")
        ];
        ArrangeGroup? held = null;
        foreach (var group in arrangeGroups)
        {
            group.Button.ContextMenu = ArrangeMenu(group.Button);
            group.Button.ContextMenuOpening += (_, e) => { e.Handled = true; OpenArrange(group); };
            group.Button.PreviewMouseLeftButtonDown += (_, _) => { held = group; arrangeHold.Start(); };
            group.Button.LostMouseCapture += (_, _) => arrangeHold.Stop();
            group.Button.Click += (_, _) => PressArrange(group.Name, Keyboard.Modifiers);
        }
        // The list takes the mouse from the button, so letting go over the button runs nothing and letting go over a
        // command runs it: press, slide, release, as in Illustrator.
        arrangeHold.Tick += (_, _) =>
        {
            arrangeHold.Stop();
            if (held is { Button.IsPressed: true } group) { group.Button.ReleaseMouseCapture(); OpenArrange(group); }
        };
        ArrangeMore.ContextMenu = ArrangeMenu(ArrangeMore);
        ArrangeMore.ContextMenuOpening += (_, e) => { e.Handled = true; OpenArrangeMore(); };
        ArrangeMore.Click += (_, _) => OpenArrangeMore();

        Point from = default;
        bool moved = false;
        ArrangeGripThumb.DragStarted += (_, _) => { from = Mouse.GetPosition(ArrangeBar); moved = false; };
        ArrangeGripThumb.DragDelta += (_, _) =>
        {
            if (!moved && (Mouse.GetPosition(ArrangeBar) - from).Length < DragThreshold) return;
            moved = true;
            var at = Mouse.GetPosition(Workspace);
            MoveArrange(at.X - from.X, at.Y - from.Y);
        };
        ArrangeGripThumb.DragCompleted += (_, e) =>
        {
            if (moved) SetArrange(LayoutOf(ArrangeBar));
            else if (!e.Canceled) SetArrange(LayoutOf(ArrangeBar) with { Wide = !LayoutOf(ArrangeBar).Wide });
        };
        ArrangeGripThumb.PreviewMouseDoubleClick += (_, e) => { e.Handled = true; SetArrange(new()); };
        Workspace.SizeChanged += (_, _) => PlaceArrange();
        ArrangeBar.SizeChanged += (_, _) => { PlaceArrange(); if (fitted) Fit(); };
        ApplyArrange();
    }

    private ContextMenu ArrangeMenu(Button anchor) => new()
    {
        Style = (Style)FindResource("ActionMenu"), PlacementTarget = anchor, Placement = PlacementMode.Right,
        HorizontalOffset = 10, VerticalOffset = -5
    };

    // What a click on a group's button does; public with the group's name for the tests, which have no Alt key.
    public void PressArrange(string name, ModifierKeys modifiers)
    {
        var group = arrangeGroups.First(item => item.Name == name);
        if (modifiers == ModifierKeys.Alt)
        {
            group.Shown = group.Commands[(Array.IndexOf(group.Commands, group.Shown) + 1) % group.Commands.Length];
            ShowArrange();
        }
        else group.Shown.Run();
    }

    public void OpenArrange(string name) => OpenArrange(arrangeGroups.First(item => item.Name == name));

    private void OpenArrange(ArrangeGroup group)
    {
        var menu = group.Button.ContextMenu!;
        menu.Items.Clear();
        menu.Items.Add(new MenuItem { Header = Loc.T(group.Name), Style = (Style)FindResource("ArrangeHead") });
        foreach (var command in group.Commands)
        {
            var item = ArrangeItem(command.Text, command.Keys, "Icon" + command.Id, command == group.Shown);
            item.IsEnabled = command.Can;
            item.Click += (_, _) => { group.Shown = command; ShowArrange(); command.Run(); };
            menu.Items.Add(item);
        }
        menu.IsOpen = true;
    }

    public void OpenArrangeMore()
    {
        var menu = ArrangeMore.ContextMenu!;
        var layout = LayoutOf(ArrangeBar);
        menu.Items.Clear();
        menu.Items.Add(new MenuItem { Header = Loc.T("ArrangeShown"), Style = (Style)FindResource("ArrangeHead") });
        void Switch(string text, string? icon, bool on, Action<bool> set)
        {
            var item = ArrangeItem(text, on ? "✓" : "", icon, false);
            (item.IsCheckable, item.IsChecked, item.StaysOpenOnClick) = (true, on, true);
            item.Click += (_, _) => { item.InputGestureText = item.IsChecked ? "✓" : ""; set(item.IsChecked); };
            menu.Items.Add(item);
        }
        foreach (var group in arrangeGroups)
            Switch(Loc.T(group.Name), "Icon" + group.Commands[0].Id, !settings.HiddenTools.Contains(group.Name), shown =>
            {
                settings.HiddenTools.Remove(group.Name);
                if (!shown) settings.HiddenTools.Add(group.Name);
                SetArrange(LayoutOf(ArrangeBar));
            });
        Switch(Loc.T("TwoColumns"), null, layout.Wide, wide => SetArrange(LayoutOf(ArrangeBar) with { Wide = wide }));
        if (layout.X is not null)
        {
            var attach = ArrangeItem(Loc.T("AttachBar"), "", null, false);
            attach.Click += (_, _) => SetArrange(LayoutOf(ArrangeBar) with { X = null, Y = null });
            menu.Items.Add(attach);
        }
        menu.IsOpen = true;
    }

    private MenuItem ArrangeItem(string text, string keys, string? icon, bool shown) => new()
    {
        Header = text, InputGestureText = keys, Style = (Style)FindResource("ArrangeItem"),
        Icon = icon is null ? null : new System.Windows.Shapes.Path
        {
            Style = (Style)FindResource("Icon"), Data = Glyph(icon),
            Stroke = shown ? (Brush)FindResource("Accent") : new SolidColorBrush(Color.FromRgb(0xC9, 0xCA, 0xD0))
        }
    };

    // The mode, the selection or the language changed
    private void ShowArrange()
    {
        ArrangeBar.Visibility = session.CanEdit && !canvasOnly && !LayoutOf(ArrangeBar).Hidden ? Visibility.Visible : Visibility.Collapsed;
        foreach (var group in arrangeGroups)
        {
            var button = group.Button;
            button.Tag = Glyph("Icon" + group.Shown.Id);
            button.IsEnabled = group.Commands.Any(command => command.Can);
            bool order = group.Name == "GroupOrder" && session.Selection is not null;
            button.ToolTip = button.IsEnabled || order ? group.Shown.Label : group.Shown.Text + " · " + Loc.T(group.Name == "GroupSpace" ? "NeedsThree" : "NeedsLayer");
            AutomationProperties.SetName(button, group.Shown.Text);
        }
    }

    private void SetArrange(PanelLayout layout)
    {
        var (old, corner) = (LayoutOf(ArrangeBar), ArrangeBar.Margin);
        settings.Panels[ArrangeBar.Name] = layout;
        ApplyArrange();
        ShowArrange();
        // Only the size changed: the place is a fraction of the travel, so it is taken again for the same corner
        if ((old.X, old.Y, old.Hidden) == (layout.X, layout.Y, layout.Hidden))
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
        static Visibility Show(bool shown) => shown ? Visibility.Visible : Visibility.Collapsed;
        bool[] on = [.. arrangeGroups.Select(group => !settings.HiddenTools.Contains(group.Name))];
        for (int i = 0; i < on.Length; i++) arrangeGroups[i].Button.Visibility = Show(on[i]);
        // Two columns fill row by row; lines between groups would leave half of a row empty
        SpaceLine.Visibility = Show(!wide && (on[0] || on[1]) && (on[2] || on[3]));
        OrderLine.Visibility = Show(!wide && on[2] && on[3]);
        MoreLine.Visibility = Show(on.Contains(true));
        ArrangeTools.Width = wide ? 68 : 34;
        ArrangeGripThumb.Tag = wide ? "wide" : null;
        PlaceArrange();
    }

    // Beside what is docked on the left; with nothing there, at the window's edge
    private double AttachedX => Docked(Core.DockSide.Left) is > 0 and var docked ? docked + Attached : Edge;

    // What the attached panel takes from the field beside the left one. The same in Logic, where it is hidden: the
    // view must not jump with the mode.
    private double ArrangeInset => LayoutOf(ArrangeBar) is { X: null, Hidden: false } ? ArrangeBar.ActualWidth + Attached : 0;

    // The panel's corner in the workspace. Near the left panel's edge it attaches there and keeps its height; near the
    // top it lines up with the left panel. Free places are fractions of the travel, as the modes bar's.
    public void MoveArrange(double x, double y)
    {
        double Part(double at, double room, double size) => Math.Clamp((at - 8) / Math.Max(1, room - size - 16), 0, 1);
        bool attach = Math.Abs(x - AttachedX) <= AttachWithin;
        settings.Panels[ArrangeBar.Name] = LayoutOf(ArrangeBar) with
        {
            X = attach ? null : Part(x, Workspace.ActualWidth, ArrangeBar.ActualWidth),
            Y = attach && Math.Abs(y - Edge) <= Edge ? null : Part(y, Workspace.ActualHeight, ArrangeBar.ActualHeight)
        };
        PlaceArrange();
    }

    private void PlaceArrange()
    {
        double At(double part, double room, double size) => Math.Round(8 + Math.Clamp(part, 0, 1) * Math.Max(0, room - size - 16));
        var layout = LayoutOf(ArrangeBar);
        ArrangeBar.Margin = new Thickness(
            layout.X is { } x ? At(x, Workspace.ActualWidth, ArrangeBar.ActualWidth) : AttachedX,
            layout.Y is { } y ? At(y, Workspace.ActualHeight, ArrangeBar.ActualHeight) : Edge, 0, 0);
    }
}

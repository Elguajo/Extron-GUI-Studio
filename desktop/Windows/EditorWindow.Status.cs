using Editor.Core;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Editor.Canvas;
using Editor.Core.Panels;

namespace Editor.Windows;

// The status bar (05-016): the panel, the problems and the saving on the left, the screen, the pointer, the grid and the
// zoom on the right. What the problems are is StatusModel's, here they get their words and icons.
public partial class EditorWindow
{
    private StatusModel status = null!;
    private Point? pointer;  // the mouse over the canvas
    private readonly DispatcherTimer messageTimer = new();

    private string PanelModel => Edition.PresetOf(session.Document) is { } preset ? Edition.PresetName(preset) : session.Document.Preset is null ? Loc.T("CustomSize") : Measure(session.Size);

    private void UpdateStatus()
    {
        var state = status.Read();
        StatusPanel.Text = session.Blank ? Loc.T("NoPanel") : $"{PanelModel} · {session.Size.Width} × {session.Size.Height}";

        ErrorCount.Text = Number(state.Errors);
        WarningCount.Text = Number(state.Warnings);
        ErrorIcon.Themed(System.Windows.Shapes.Shape.StrokeProperty, state.Errors > 0 ? "Problem" : "Dim");
        WarningIcon.Themed(System.Windows.Shapes.Shape.StrokeProperty, state.Warnings > 0 ? "Caution" : "Dim");
        string problems = Loc.Format("Problems", state.Errors, state.Warnings);
        StatusProblems.ToolTip = problems;
        AutomationProperties.SetName(StatusProblems, problems);

        if (session.Trying)
            Status.Text = Loc.Format("TryStatus", session.Screen(session.TryPage!).Name + (session.TryPopup is { } p ? $" + {session.Screen(p).Name}" : ""));
        else if (!messageTimer.IsEnabled) Status.Text = "";
        // Try's line names its page, and its mouse is a finger
        StatusProblems.Visibility = StatusScreen.Visibility = StatusPointer.Visibility = session.Trying ? Visibility.Collapsed : Visibility.Visible;
        StatusScreen.Text = state.Selected == 0 ? state.ScreenName : Loc.Format("SelectedCount", state.ScreenName, state.Selected);
        StatusScreen.ToolTip = state.ScreenName;
        bool refreshing = updating;
        updating = true;  // shown here, not turned by the user
        StatusGrid.IsChecked = settings.DottedGrid;
        var lines = commands["OutlineView"];
        (StatusOutline.IsEnabled, StatusOutline.IsChecked) = (lines.Can, outlines && lines.Can);
        updating = refreshing;
        Tip.Set(StatusOutline, lines);
        Tip.Set(StatusKeys, Loc.T("ShortcutsTitle"), commands["KeysCommand"].Keys);
        ShowSaved();
        ShowPointer();
        ShowTopBar();
    }

    private void ShowSaved()
    {
        StatusSave.Visibility = session.Blank ? Visibility.Collapsed : Visibility.Visible;
        bool untitled = tab is { File: null };
        StatusSave.Content = Loc.T(Modified || untitled ? "NotSaved" : !copyOnly ? "Saved" : Sample(path) ? "Example" : "CopyOnly");
        string project = "\n" + Loc.Format("ProjectTip", session.Document.Name);
        if (copyOnly && !untitled) StatusSave.ToolTip = Loc.Format("ExampleTip", path) + project;
        else Tip.Set(StatusSave, commands["SaveProject"].Text, commands["SaveProject"].Keys, "\n" + (untitled ? tab!.Tip : path) + project);
        StatusSave.Themed(ForegroundProperty, Modified ? "Text" : "Dim");
    }

    private void ShowPointer() => StatusPointer.Text =
        !session.Trying && pointer is { } at && SceneLayout.Hit(session, camera, at.X, at.Y) is { } on
            ? $"X {Number((int)on.X)}  Y {Number((int)on.Y)}" : "";

    private void ShowZoom()
    {
        ZoomValue.Content = $"{Math.Round(camera.Scale * 100)}%";
        ShowPointer();
    }

    // A message for a moment, as Figma's "Copied to clipboard". Public for the tests: they leave the clipboard alone.
    public void Say(string text, double seconds = 1.6)
    {
        messageTimer.Interval = TimeSpan.FromSeconds(seconds);
        Status.Text = text.Split('\n')[0];
        messageTimer.Tick -= MessageOver;
        messageTimer.Tick += MessageOver;
        messageTimer.Stop();
        messageTimer.Start();
    }

    private void MessageOver(object? sender, EventArgs e)
    {
        messageTimer.Stop();
        UpdateStatus();
    }

    private void StatusSaveClick(object sender, RoutedEventArgs e) => SaveInteractive();

    private void StatusGridToggled(object sender, RoutedEventArgs e) { if (!updating) ShowGrid(StatusGrid.IsChecked == true); }

    private void StatusOutlineToggled(object sender, RoutedEventArgs e) { if (!updating) ShowOutlines(StatusOutline.IsChecked == true); }

    private void ProblemsClick(object sender, RoutedEventArgs e) => ProblemMenu().IsOpen = true;

    // The list over the bar; a line leads to its layer. Public for the tests.
    public ContextMenu ProblemMenu()
    {
        var menu = Menu(StatusProblems);
        menu.Placement = PlacementMode.Top;
        menu.MaxHeight = 360;
        foreach (var problem in status.Read().Problems)
        {
            var item = new MenuItem
            {
                Style = (Style)FindResource("ArrangeItem"),
                Header = (problem.LayerName ?? problem.ScreenName) is { } name ? Loc.Format(problem.Kind.ToString(), name, problem.Number ?? "") : Loc.T("LostLink"),
                InputGestureText = problem.LayerName is null ? "" : problem.ScreenName ?? "",
                IsEnabled = problem.Screen is not null,
                Icon = new System.Windows.Shapes.Path
                {
                    Style = (Style)FindResource("Icon"), Data = Glyph(problem.Error ? "IconError" : "IconWarning")
                }.Themed(System.Windows.Shapes.Shape.StrokeProperty, problem.Error ? "Problem" : "Caution")
            };
            item.Click += (_, _) => { status.Show(problem); FocusScreen(); };
            menu.Items.Add(item);
        }
        if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Style = (Style)FindResource("ArrangeHead"), Header = Loc.T("NoProblems") });
        var idle = status.Idle();
        if (idle.Count > 0) menu.Items.Add(new MenuItem { Style = (Style)FindResource("ArrangeHead"), Header = Loc.T("IdleHead") });
        foreach (var screen in idle)
        {
            var item = new MenuItem
            {
                Style = (Style)FindResource("ArrangeItem"), Header = screen.ScreenName, InputGestureText = Number(screen.Buttons.Count),
                Icon = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = Glyph("IconLink") }.Themed(System.Windows.Shapes.Shape.StrokeProperty, "Dim")
            };
            item.Click += (_, _) => { status.Show(screen); FocusScreen(); };
            menu.Items.Add(item);
        }
        return menu;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Extron.Studio.Canvas;
using Extron.Studio.Core;
using Extron.Studio.Core.Panels;

namespace Extron.Studio.Windows;

// The project tabs (05-054) in the top bar between the side panels, as Figma's: a click shows a project as it was left,
// a drag moves its tab, the cross or the middle button closes it, the plus opens an empty canvas. The home page beside
// them is not a tab (05-074, EditorWindow.Home.cs): while it is open none of them is the current one.
public partial class EditorWindow
{
    private const double PlusWidth = 34, HomeSideMost = 400;
    private readonly ObservableCollection<ProjectTab> row = [];
    private ProjectTab? tab;       // the project the window works with, under the home page too
    private ProjectTab? heldTab;   // under the pressed mouse

    // Public for the tests
    public IReadOnlyList<ProjectTab> Projects => [.. row];
    public ProjectTab? Project => tab;

    private void SetupTabs()
    {
        ProjectTabs.ItemsSource = row;
        NewTabButton.Click += (_, _) => RunFromMenu(commands["NewCommand"]);
        ProjectTabs.PreviewMouseDown += TabDown;
        ProjectTabs.PreviewMouseMove += (_, e) => { if (heldTab is not null) DragTab(heldTab, e.GetPosition(ProjectTabs).X); };
        ProjectTabs.PreviewMouseLeftButtonUp += (_, _) => { if (heldTab is not null) ProjectTabs.ReleaseMouseCapture(); };
        ProjectTabs.LostMouseCapture += (_, _) => heldTab = null;
    }

    private void TabDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not FrameworkElement { DataContext: ProjectTab under } on) return;
        if (e.ChangedButton == MouseButton.Middle) { e.Handled = true; CloseTab(under); return; }
        if (e.ChangedButton != MouseButton.Left || InCross(on)) return;
        e.Handled = true;
        ShowTab(under);
        // A field with a wrong value may have asked something in between
        if (e.LeftButton != MouseButtonState.Pressed || !under.Current) return;
        ProjectTabs.CaptureMouse();
        heldTab = under;
    }

    private static bool InCross(DependencyObject? on)
    {
        for (; on is not null and not RadioButton; on = VisualTreeHelper.GetParent(on)) if (on is ButtonBase) return true;
        return false;
    }

    // A screen reader chose it; a click is taken by TabDown, and the binding only follows
    private void TabChecked(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is ProjectTab { Current: false } chosen) ShowTab(chosen);
    }

    private void TabCloseClick(object sender, RoutedEventArgs e) => CloseTab((ProjectTab)((FrameworkElement)sender).DataContext);

    // Public for the tests, which have no mouse. x is in the row.
    public void DragTab(ProjectTab held, double x)
    {
        int at = row.IndexOf(held);
        if (at < 0) return;
        int to = TabRow.Place([.. row.Select(one => one.Width)], at, x);
        if (to != at) row.Move(at, to);
    }

    public void ShowTab(ProjectTab next)
    {
        if (!row.Contains(next)) return;
        if (next != tab)
        {
            Leave();
            Enter(next);
        }
        else if (WelcomeOpen) CloseWelcome();
    }

    // Ctrl+Tab goes round, from the home page to the first or the last
    private void StepTab(int step)
    {
        int at = WelcomeOpen ? (step > 0 ? -1 : row.Count) : row.IndexOf(tab!);
        ShowTab(row[(at + step + row.Count) % row.Count]);
    }

    public void CloseTab(ProjectTab closing)
    {
        if (!row.Contains(closing)) return;
        bool welcome = WelcomeOpen;
        var before = tab;
        if (!MayClose(closing)) return;
        if (closing == tab) Leave();  // may write its last draft, so the draft goes after it
        int place = row.IndexOf(closing);
        row.Remove(closing);
        LetGo(closing);
        if (closing == tab)
        {
            tab = null;
            if (row.Count == 0)
            {
                SetSession(EmptySession());
                ShowWelcome();
                return;
            }
            // Asked about, a tab behind was shown for the question
            Enter(before is not null && before != closing ? before : row[TabRow.After(place, row.Count)]);
        }
        if (welcome) ShowWelcome();
        ShowTabs();
    }

    private static EditorSession EmptySession() => EditorSession.Empty();

    // What is under way in the shown project ends, and its view is kept
    private void Leave()
    {
        if (openField is not null) Surface.Focus();
        if (Trying) ToggleTry();
        EndTool(commit: false);
        EndPan();
        choice.HoldHand(false);
        ChooseTool(ToolChoice.Move);
        if (tab is null) return;
        if (Modified) FlushDraft();
        (tab.View, tab.Fitted) = (camera, fitted);
    }

    private void Enter(ProjectTab next)
    {
        tab = next;
        hover = hoverLink = null;
        SetSession(next.Session);
        (camera, fitted) = (next.View, next.Fitted);
        WelcomeLayer.Visibility = Visibility.Collapsed;
        Workspace.Visibility = Visibility.Visible;
        Remember();
        UpdateCaption();
        if (fitted) Fit(); else ShowZoom();
        Refresh();
        if (IsLoaded) { PrepareInspectorLayouts(); Surface.Focus(); }
    }

    private void ShowTabs()
    {
        foreach (var one in row) one.Current = !WelcomeOpen && one == tab;
        FitTabs();
    }

    // From the left side panel's edge to the right one's, as the Control Panel below; where a panel is folded or away, as
    // far as the buttons beside the tabs
    private void FitTabs()
    {
        if (TopBar.ActualWidth <= 0 || !TopTools.IsArrangeValid || !FindButton.IsArrangeValid) return;
        double tools = TopTools.TranslatePoint(new Point(TopTools.ActualWidth, 0), TopBar).X;
        double find = FindButton.TranslatePoint(new Point(), TopBar).X;
        double start = Math.Max(tools, Docked(DockSide.Left)), end = find - 8;
        if (!WelcomeOpen) end = Math.Min(end, TopBar.ActualWidth - Docked(DockSide.Right));
        else
        {
            // The page's side ends where the tabs begin, so they stay in place; both panels docked at the left are too wide for it
            start = Math.Min(start, Math.Max(tools, HomeSideMost));
            HomeSide.Width = start;
        }
        TopTabs.Margin = new(start, 0, 0, -1);
        double room = Math.Max(0, end - start);
        TopTabs.Width = room;
        var (each, shown) = TabRow.Widths(row.Count, room - PlusWidth);
        foreach (var one in row) one.Width = one.Current ? shown : each;
    }
}

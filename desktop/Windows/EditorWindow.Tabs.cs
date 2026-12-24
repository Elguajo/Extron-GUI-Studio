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
// a drag moves its tab, the cross or the middle button closes it, the plus opens an empty canvas.
public partial class EditorWindow
{
    private const double PlusWidth = 34;
    private readonly ObservableCollection<WindowTab> row = [];
    private readonly WindowTab startTab = new();
    private ProjectTab? tab;       // the project the window works with, under the start screen too
    private WindowTab? heldTab;    // under the pressed mouse

    // Public for the tests
    public IReadOnlyList<ProjectTab> Projects => [.. row.OfType<ProjectTab>()];
    public ProjectTab? Project => tab;
    public IReadOnlyList<WindowTab> TabsShown => row;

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
        if (e.OriginalSource is not FrameworkElement { DataContext: WindowTab under } on) return;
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
        if (((FrameworkElement)sender).DataContext is WindowTab { Current: false } chosen) ShowTab(chosen);
    }

    private void TabCloseClick(object sender, RoutedEventArgs e) => CloseTab((WindowTab)((FrameworkElement)sender).DataContext);

    // Public for the tests, which have no mouse. x is in the row.
    public void DragTab(WindowTab held, double x)
    {
        int at = row.IndexOf(held);
        if (held is not ProjectTab || at < 0) return;
        int to = TabRow.Place([.. Projects.Select(one => one.Width)], at, x);
        if (to != at) row.Move(at, to);
    }

    public void ShowTab(WindowTab next)
    {
        if (next is not ProjectTab project || !row.Contains(next)) return;
        if (project != tab)
        {
            Leave();
            Enter(project);
        }
        else if (WelcomeOpen) CloseWelcome();
    }

    // Ctrl+Tab goes round, from the start screen too
    private void StepTab(int step)
    {
        var projects = Projects;
        int at = WelcomeOpen ? (step > 0 ? -1 : projects.Count) : projects.TakeWhile(one => one != tab).Count();
        ShowTab(projects[(at + step + projects.Count) % projects.Count]);
    }

    private void CloseShownTab() => CloseTab(WelcomeOpen ? startTab : tab!);

    public void CloseTab(WindowTab closing)
    {
        if (closing == startTab) { if (canResume) CloseWelcome(); return; }
        if (closing is not ProjectTab project || !row.Contains(closing)) return;
        bool welcome = WelcomeOpen;
        var before = tab;
        if (!MayClose(project)) return;
        if (project == tab) Leave();  // may write its last draft, so the draft goes after it
        int place = Projects.TakeWhile(one => one != project).Count();
        row.Remove(project);
        LetGo(project);
        if (project == tab)
        {
            tab = null;
            var left = Projects;
            if (left.Count == 0)
            {
                SetSession(EmptySession());
                ShowWelcome();
                return;
            }
            // Asked about, a tab behind was shown for the question
            Enter(before is not null && before != project ? before : left[TabRow.After(place, left.Count)]);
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

    // The last tab is the start screen while it is open
    private void ShowTabs()
    {
        if (WelcomeOpen && !row.Contains(startTab)) row.Add(startTab);
        else if (!WelcomeOpen) row.Remove(startTab);
        startTab.Closes = canResume;
        foreach (var one in row) one.Current = one == (WelcomeOpen ? startTab : tab);
        FitTabs();
    }

    // From the left side panel's edge to the right one's, as the Control Panel below; where a panel is folded or away, as
    // far as the buttons beside the tabs
    private void FitTabs()
    {
        if (TopBar.ActualWidth <= 0 || !TopTools.IsArrangeValid || !FindButton.IsArrangeValid) return;
        double tools = TopTools.TranslatePoint(new Point(TopTools.ActualWidth, 0), TopBar).X;
        double find = FindButton.TranslatePoint(new Point(), TopBar).X;
        double start = Math.Max(tools, Docked(DockSide.Left)), end = Math.Min(find - 8, TopBar.ActualWidth - Docked(DockSide.Right));
        TopTabs.Margin = new(start, 0, 0, -1);
        double room = Math.Max(0, end - start);
        TopTabs.Width = room;
        var (each, shown) = TabRow.Widths(row.Count, room - PlusWidth);
        foreach (var one in row) one.Width = one.Current ? shown : each;
    }
}

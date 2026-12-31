using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Core;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Panels;

namespace Editor.Windows;

public partial class EditorWindow : IControlPanelHost, IInspectorHost, IFieldHost
{
    // Keep the original cards and controls alive. Only their chrome and position change.
    // The side panels fold, dock and float (EditorWindow.Sides.cs), the bar with the modes only moves. The tools
    // are fixed and need nothing from here.
    private sealed record FloatingBar(Card Card, UIElement Body, Thumb? Grip, DockPanel Header,
        string Label, double Width, Button? Fold, FrameworkElement? Tabs, Button? Back);
    private readonly List<FloatingBar> bars = [];

    private void SetupBars()
    {
        AddBar(LeftPanel, "LayersBar", folds: true);
        AddBar(RightPanel, "InspectorBar", folds: true);
        AddBar(Bar, "ModesBar");
        Panel.SetZIndex(Bar, 3);    // it can land on another card and a panel on it: it stays above, so it is never lost
        Bar.SizeChanged += (_, _) => PositionBar();
        Workspace.SizeChanged += (_, _) => PositionBar();
        SetupArrange();
        SetupSides();
    }

    // Settings written while every card could move and fold may still hold a place for a side panel or a folded
    // bar: both are ignored. A side panel has a place only while it floats.
    private PanelLayout LayoutOf(Card card)
    {
        // Panels that share a place have one layout and their own widths
        var layout = settings.Panels.GetValueOrDefault(Tabbed && card == RightPanel ? LeftPanel.Name : card.Name) ?? new();
        layout = layout with { Width = settings.Panels.GetValueOrDefault(card.Name)?.Width };
        return card == Bar || card == ArrangeBar ? layout with { Folded = false }
            : layout.Own ? layout with { Floating = false }
            : layout.Floating ? layout : new(layout.Folded, Side: layout.Side, Width: layout.Width, Place: layout.Place);
    }
    private bool Folded(Card card) => LayoutOf(card).Folded;

    private void AddBar(Card card, string label, bool folds = false)
    {
        var body = card.Child;
        card.Child = null;
        var group = new DockPanel();
        var header = new DockPanel { LastChildFill = folds };
        var grip = folds ? CreateSideGrip(card) : CreateGrip(card);
        var fold = folds ? CreateFold(card, label) : null;
        var tabs = folds ? CreateSideTabs(card) : null;
        var back = folds ? CreateBack(card) : null;
        var bar = new FloatingBar(card, body, grip, header, label, card.Width, fold, tabs, back);
        bars.Add(bar);
        if (fold is not null)
        {
            DockPanel.SetDock(fold, Dock.Right);
            header.Children.Add(fold);
            fold.Click += (_, _) => Fold(card, !Folded(card));
            DockPanel.SetDock(back!, Dock.Right);
            header.Children.Add(back);
            DockPanel.SetDock(tabs!, Dock.Left);
            header.Children.Add(tabs);
        }
        header.Children.Add(grip);
        // A docked panel starts at the top bar: its first points would move the window instead
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(header, true);
        group.Children.Add(header);
        group.Children.Add(body);
        card.Child = group;
        if (fold is null)
        {
            card.RenderTransform = new TranslateTransform();
            grip.PreviewMouseDoubleClick += (_, e) =>
            {
                e.Handled = true;
                SetBar(bar, new());
            };
        }
        ApplyBar(bar);
    }

    private Thumb CreateGrip(Card card)
    {
        var grip = new Thumb { Template = (ControlTemplate)FindResource("PanelGrip"), Cursor = Cursors.SizeAll,
            Focusable = false, MinWidth = 15, MinHeight = 18 };
        AutomationProperties.SetAutomationId(grip, card.Name + "Grip");
        Point offset = default;
        grip.DragStarted += (_, _) => offset = Mouse.GetPosition(card);
        grip.DragDelta += (_, _) =>
        {
            var at = Mouse.GetPosition(Workspace);
            MoveBar(at.X - offset.X, at.Y - offset.Y);
        };
        grip.DragCompleted += (_, _) => settings.Save();
        return grip;
    }

    // Quiet as the top bar's buttons, with the picture the same command has in the menu Panels
    private Button CreateFold(Card card, string label)
    {
        var icon = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = (Geometry)FindResource("Icon" + label) };
        var toggle = new Button { Style = (Style)FindResource("Flat"), Width = 28, Padding = default, Content = icon };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(Button.Foreground)) { Source = toggle });
        AutomationProperties.SetAutomationId(toggle, card.Name + "Toggle");
        return toggle;
    }

    // Only in the panel's own window, where a window has its close button: the panel goes back to its side
    private Button CreateBack(Card card)
    {
        var icon = new System.Windows.Shapes.Path { Style = (Style)FindResource("Icon"), Data = (Geometry)FindResource("IconDockBack") };
        var back = new Button { Style = (Style)FindResource("Flat"), Width = 28, Height = 22, Padding = default, Margin = new(0, 2, 0, 0), Content = icon };
        icon.SetBinding(System.Windows.Shapes.Shape.StrokeProperty, new Binding(nameof(Button.Foreground)) { Source = back });
        AutomationProperties.SetAutomationId(back, card.Name + "Back");
        back.Click += (_, _) => DetachSide(card.Name, false);
        return back;
    }

    private void SetBar(FloatingBar bar, PanelLayout layout)
    {
        Put(bar.Card, layout);
        ApplyBar(bar);
        settings.Save();
        if (fitted) Fit();
    }

    private void ApplyBar(FloatingBar bar)
    {
        // Two in one place change together
        if (Tabbed && bar.Fold is not null) foreach (var one in bars.Where(one => one.Fold is not null)) DressBar(one);
        else DressBar(bar);
        if (bar.Card == Bar) PositionBar(); else PlaceSides();
    }

    private void DressBar(FloatingBar bar)
    {
        bool folded = Folded(bar.Card);
        bool own = Own(bar.Card);
        bool headerAbove = bar.Fold is not null && (!folded || own);
        DockPanel.SetDock(bar.Header, headerAbove ? Dock.Top : Dock.Left);
        bar.Header.Height = headerAbove ? Tabbed && !folded ? 32 : own ? OwnHead : 24 : double.NaN;
        // Docked and folded: Illustrator's narrow column, the button on top; floating and folded: the head alone
        bool strip = bar.Fold is not null && folded && !Floating(bar.Card) && !own;
        if (bar.Fold is { } fold)
        {
            bar.Header.Width = strip ? Strip - 1 : double.NaN;
            DockPanel.SetDock(fold, strip ? Dock.Top : Dock.Right);
            if (bar.Grip is { } dots) (dots.VerticalContentAlignment, dots.Padding) = strip ? (VerticalAlignment.Top, new Thickness(0, 10, 0, 0)) : (VerticalAlignment.Center, default);
            bar.Back!.Visibility = own ? Visibility.Visible : Visibility.Collapsed;
            bar.Tabs!.Visibility = Tabbed && !folded ? Visibility.Visible : Visibility.Collapsed;
            fold.Height = strip ? 28 : 22;
            fold.Margin = strip ? new Thickness(0, 4, 0, 0) : new Thickness(0, 2, 4, 0);
        }
        bar.Body.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        bar.Card.Width = own ? double.NaN : strip ? Strip : folded ? double.NaN : bar.Fold is null ? bar.Width : SideWidth(bar.Card);
        LabelBar(bar);
    }

    private void LabelBar(FloatingBar bar)
    {
        if (bar.Fold is { } fold)
        {
            string tip = Loc.T(Folded(bar.Card) ? "ExpandBar" : "FoldBar") + " · " + Loc.T(bar.Label);
            fold.ToolTip = tip;
            AutomationProperties.SetName(fold, tip);
        }
        if (bar.Back is { } back)
        {
            back.ToolTip = Loc.T("DockBack");
            AutomationProperties.SetName(back, Loc.T("DockBack") + " · " + Loc.T(bar.Label));
        }
        if (WindowOf(bar.Card) is { } window && !Behind(bar.Card)) window.Title = $"{Loc.T(bar.Label)} — {Edition.Name}";
        if (bar.Grip is not { } grip) return;
        grip.ToolTip = Loc.T(bar.Fold is null ? "DragBar" : "SideGrip");
        AutomationProperties.SetName(grip, Loc.T(bar.Label));
    }

    // Fractions of the remaining travel preserve edge alignment when the bar changes size or DPI.
    public void MoveBar(double x, double y)
    {
        double width = Math.Max(1, Workspace.ActualWidth - Bar.ActualWidth - 16);
        double height = Math.Max(1, Workspace.ActualHeight - Bar.ActualHeight - 16);
        settings.Panels[Bar.Name] = new(X: Math.Clamp((x - 8) / width, 0, 1), Y: Math.Clamp((y - 8) / height, 0, 1));
        PositionBar();
    }

    private void PositionBar()
    {
        var layout = LayoutOf(Bar);
        var shift = (TranslateTransform)Bar.RenderTransform;
        if (layout is not { X: { } x, Y: { } y }) { shift.X = shift.Y = 0; return; }
        if (!Bar.IsVisible || !Bar.IsArrangeValid) return;
        var origin = Bar.TranslatePoint(new Point(), Workspace);
        shift.X += 8 + Math.Clamp(x, 0, 1) * Math.Max(0, Workspace.ActualWidth - Bar.ActualWidth - 16) - origin.X;
        shift.Y += 8 + Math.Clamp(y, 0, 1) * Math.Max(0, Workspace.ActualHeight - Bar.ActualHeight - 16) - origin.Y;
    }

    // The Control Panel is an element of its own (05-086): here is when it is seen and what it may ask the window for
    private void SetupControlBar()
    {
        SetupCustomize();
        ControlStrip.Setup(this);
        InspectorCard.Setup(this);
        ControlStrip.CustomizeButton.Click += (_, _) => Customize(!ArrangingBar);
        ControlStrip.SizeChanged += (_, e) => { if (e.HeightChanged) PlaceSides(); };
        ControlBack.Click += (_, _) => RunFromMenu(commands["ControlBar"]);
        CustomizeDone.Click += (_, _) => Customize(false);
        CustomizeReset.Click += (_, _) => filling?.Reset();
        CustomizeSearch.TextChanged += (_, _) => ShowBarList();
    }

    private void ShowControlBar(bool shown)
    {
        settings.ControlBarHidden = !shown;
        settings.Save();
        if (!shown && ArrangingBar) Customize(false);
        UpdateControlBar();
    }

    private void UpdateControlBar()
    {
        if (session is null || ControlStrip.Updating) return;
        bool shown = !settings.ControlBarHidden && !canvasOnly && !WelcomeOpen;
        ControlBack.Visibility = settings.ControlBarHidden && !session.Trying && !WelcomeOpen ? Visibility.Visible : Visibility.Collapsed;
        if (shown != (ControlStrip.Visibility == Visibility.Visible))
        {
            ControlStrip.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            PlaceSides();  // they reach as high as it does
        }
        // The toolbar and the properties are of Design alone and go with the canvas alone
        if (Customizing && (ArrangingBar ? !shown || session.Trying : canvasOnly || WelcomeOpen || !session.CanEdit)) Customize(false);
        if (shown) ControlStrip.Update(ArrangingBar ? () => ShowFilling(barFilling) : null);
        else ControlStrip.CloseLists();
    }

    public ControlPanel ControlPanel => ControlStrip;  // for the tests

    EditorSession IPanelHost.Session => session;
    AppSettings IPanelHost.Settings => settings;
    IReadOnlyDictionary<string, Command> IControlPanelHost.Commands => commands;
    InspectorModel IPanelHost.Inspector => inspector;
    void IControlPanelHost.Run(Command command) => RunFromMenu(command);
    void IControlPanelHost.RefreshPanel() => UpdateControlBar();
    FieldEditor IPanelHost.Fields => fields;
    void IControlPanelHost.CommitGeometry(Action change) => CommitGeometry(change);
    void IPanelHost.OpenBehavior(object sender, RoutedEventArgs e) => BehaviorClick(sender, e);
    void IPanelHost.CopyText(string text) => Copy(text);
    void IControlPanelHost.OpenTargets(Button anchor, IReadOnlyList<string> sources)
    {
        var menu = Menu(anchor);
        Targets(menu, sources);
        menu.IsOpen = true;
    }

    string IInspectorHost.PanelModel => PanelModel;
    void IInspectorHost.ArrangeSections() => CustomizeSections(!ArrangingSections);

    // The colours of the project under a swatch of the right panel (05-063)
    void IInspectorHost.OpenColors(Button swatch, string field)
    {
        if (!session.CanEdit) return;
        fields.Finish();
        if (ControlCatalog.RoleOf(field) is { } role) session.ShowState(role);
        ControlStrip.OpenColors(swatch, field);
    }

    // What the typing in a field asks (05-091)
    EditorSession IFieldHost.Session => session;
    InspectorModel IFieldHost.Inspector => inspector;
    bool IFieldHost.Refreshing => updating;
    void IFieldHost.LeaveField() => Surface.Focus();
    void IFieldHost.DragField(string field, TextBox box)
    {
        // A refused value was said in a dialog: the button is up again
        if (Mouse.LeftButton == MouseButtonState.Pressed) PullField(field, box, Pointer(Surface));
    }
    void IFieldHost.Refuse(string reason) => Dialog.Ask(this, Loc.T("InvalidProperty"), reason, Loc.T("Ok"));
    void IFieldHost.RefreshPanel() => UpdateControlBar();

    public void ResetBars()
    {
        settings.Panels.Clear();
        settings.SideTab = null;
        settings.ScreensFolded = settings.LayersFolded = false;
        ShowListHeads();
        settings.ControlBarHidden = false;  // what stands on the panels has its own reset
        UpdateControlBar();
        ShowCanvasOnly(false);
        foreach (var bar in bars) ApplyBar(bar);
        ApplyArrange();
        ShowArrange();
        settings.Save();
        if (fitted) Fit();
    }
}

using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Extron.Studio.Windows;

public partial class EditorWindow
{
    // Keep the original cards and controls alive. Only their chrome and position change.
    // The side panels fold, dock and float (EditorWindow.Sides.cs), the bar with the modes only moves. The tools
    // are fixed and need nothing from here.
    private sealed record FloatingBar(Card Card, UIElement Body, Thumb? Grip, DockPanel Header,
        string Label, double Width, FoldButton? Fold);
    private sealed record FoldButton(Button Toggle, TextBlock Symbol, System.Windows.Shapes.Path Chevron);
    private readonly List<FloatingBar> bars = [];

    private void SetupBars()
    {
        AddBar(LeftPanel, "LayersBar", "\uE8FD");
        AddBar(RightPanel, "InspectorBar", "\uE9E9");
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
        var layout = settings.Panels.GetValueOrDefault(card.Name) ?? new();
        return card == Bar || card == ArrangeBar ? layout with { Folded = false }
            : layout.Floating ? layout : new(layout.Folded, Side: layout.Side);
    }
    private bool Folded(Card card) => LayoutOf(card).Folded;

    private void AddBar(Card card, string label, string? foldSymbol = null)
    {
        var body = card.Child;
        card.Child = null;
        var group = new DockPanel();
        var header = new DockPanel { LastChildFill = foldSymbol is not null };
        var grip = foldSymbol is null ? CreateGrip(card) : CreateSideGrip(card);
        var fold = foldSymbol is null ? null : CreateFold(card, foldSymbol);
        var bar = new FloatingBar(card, body, grip, header, label, card.Width, fold);
        bars.Add(bar);
        if (fold is not null)
        {
            DockPanel.SetDock(fold.Toggle, Dock.Right);
            header.Children.Add(fold.Toggle);
            fold.Toggle.Click += (_, _) => Fold(card, !Folded(card));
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

    private FoldButton CreateFold(Card card, string symbol)
    {
        var icon = new TextBlock
        {
            Text = symbol, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 7, 0)
        };
        var chevron = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 1,1 L 6,6 1,11 M 7,1 L 12,6 7,11"),
            Stroke = Brushes.WhiteSmoke, StrokeThickness = 1.7, StrokeLineJoin = PenLineJoin.Round,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center, RenderTransformOrigin = new Point(.5, .5)
        };
        var toggle = new Button
        {
            Style = (Style)FindResource("Flat"), Padding = new Thickness(6, 0, 6, 0),
            MinWidth = 26, MinHeight = 24, Background = (Brush)FindResource("Panel3"),
            Foreground = Brushes.WhiteSmoke,
            Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { icon, chevron } }
        };
        AutomationProperties.SetAutomationId(toggle, card.Name + "Toggle");
        return new(toggle, icon, chevron);
    }

    private void SetBar(FloatingBar bar, PanelLayout layout)
    {
        settings.Panels[bar.Card.Name] = layout;
        ApplyBar(bar);
        settings.Save();
        if (fitted) Fit();
    }

    private void ApplyBar(FloatingBar bar)
    {
        bool folded = Folded(bar.Card);
        bool headerAbove = bar.Fold is not null && !folded;
        DockPanel.SetDock(bar.Header, headerAbove ? Dock.Top : Dock.Left);
        bar.Header.Height = headerAbove ? 24 : double.NaN;
        // Docked and folded: Illustrator's narrow column, the arrow on top; floating and folded: the head alone
        bool strip = bar.Fold is not null && folded && !Floating(bar.Card);
        if (bar.Fold is { } fold)
        {
            // Point toward the panel's own edge when collapsing, back into the workspace when opening.
            fold.Chevron.RenderTransform = new RotateTransform((SideOf(bar.Card) == Core.DockSide.Left ? 180 : 0) + (folded ? 180 : 0));
            bar.Header.Width = strip ? Strip - 1 : double.NaN;
            DockPanel.SetDock(fold.Toggle, strip ? Dock.Top : Dock.Right);
            ((StackPanel)fold.Toggle.Content).Orientation = strip ? Orientation.Vertical : Orientation.Horizontal;
            fold.Symbol.Margin = strip ? new Thickness(0, 5, 0, 7) : new Thickness(1, 0, 7, 0);
            fold.Chevron.Margin = strip ? new Thickness(0, 0, 0, 5) : default;
            if (bar.Grip is { } dots) (dots.VerticalContentAlignment, dots.Padding) = strip ? (VerticalAlignment.Top, new Thickness(0, 10, 0, 0)) : (VerticalAlignment.Center, default);
            fold.Toggle.Margin = strip ? new Thickness(4, 4, 4, 0) : default;
            fold.Symbol.Visibility = folded ? Visibility.Visible : Visibility.Collapsed;
        }
        bar.Body.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        bar.Card.Width = strip ? Strip : folded ? double.NaN : bar.Width;
        LabelBar(bar);
        if (bar.Card == Bar) PositionBar(); else PlaceSides();
    }

    private void LabelBar(FloatingBar bar)
    {
        if (bar.Fold is { } fold)
        {
            string tip = Loc.T(Folded(bar.Card) ? "ExpandBar" : "FoldBar") + " · " + Loc.T(bar.Label);
            fold.Toggle.ToolTip = tip;
            AutomationProperties.SetName(fold.Toggle, tip);
        }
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

    public void ResetBars()
    {
        settings.Panels.Clear();
        settings.HiddenTools.Clear();
        settings.ControlBarHidden = false;  // what stands on it has its own reset
        UpdateControlBar();
        ShowCanvasOnly(false);
        foreach (var bar in bars) ApplyBar(bar);
        ApplyArrange();
        ShowArrange();
        settings.Save();
        if (fitted) Fit();
    }
}

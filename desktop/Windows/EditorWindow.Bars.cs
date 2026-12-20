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
    // Only the side panels fold: the modes, tools and zoom bars are small and always needed, so they just move.
    private sealed record FloatingBar(Card Card, UIElement Body, Thumb Grip, DockPanel Header,
        string Label, double Width, FoldButton? Fold);
    private sealed record FoldButton(Button Toggle, TextBlock Symbol, System.Windows.Shapes.Path Chevron);
    private readonly List<FloatingBar> bars = [];
    private int topBar;

    private void SetupBars()
    {
        AddBar(LeftPanel, "LayersBar", "\uE8FD");
        AddBar(RightPanel, "InspectorBar", "\uE9E9");
        AddBar(Bar, "ModesBar");
        AddBar(ToolBar, "ToolsName");
        AddBar(ZoomBar, "ZoomBarName");
        Workspace.SizeChanged += (_, _) => { foreach (var bar in bars) PositionBar(bar); };
    }

    private PanelLayout LayoutOf(Card card) => settings.Panels.GetValueOrDefault(card.Name) ?? new();
    // Settings written while every bar could fold may still hold a folded small bar: it opens expanded.
    private bool Folded(Card card) => (card == LeftPanel || card == RightPanel) && LayoutOf(card).Folded;

    private void AddBar(Card card, string label, string? foldSymbol = null)
    {
        var body = card.Child;
        card.Child = null;
        var group = new DockPanel();
        var header = new DockPanel();
        var grip = new Thumb { Template = (ControlTemplate)FindResource("PanelGrip"), Cursor = Cursors.SizeAll,
            Focusable = false, MinWidth = 15, MinHeight = 18 };
        AutomationProperties.SetAutomationId(grip, card.Name + "Grip");
        var fold = foldSymbol is null ? null : CreateFold(card, foldSymbol);
        var bar = new FloatingBar(card, body, grip, header, label, card.Width, fold);
        bars.Add(bar);
        if (fold is not null)
        {
            DockPanel.SetDock(fold.Toggle, Dock.Right);
            header.Children.Add(fold.Toggle);
            fold.Toggle.Click += (_, _) => SetBar(bar, LayoutOf(card) with { Folded = !Folded(card) });
        }
        header.Children.Add(grip);
        group.Children.Add(header);
        group.Children.Add(body);
        card.Child = group;
        card.RenderTransform = new TranslateTransform();
        card.SizeChanged += (_, _) => PositionBar(bar);
        card.PreviewMouseDown += (_, _) => Panel.SetZIndex(card, ++topBar);
        Point offset = default;
        grip.DragStarted += (_, _) => offset = Mouse.GetPosition(card);
        grip.DragDelta += (_, _) =>
        {
            var at = Mouse.GetPosition(Workspace);
            MoveBar(card, at.X - offset.X, at.Y - offset.Y);
        };
        grip.DragCompleted += (_, _) => settings.Save();
        grip.PreviewMouseDoubleClick += (_, e) =>
        {
            e.Handled = true;
            SetBar(bar, new());
        };
        ApplyBar(bar);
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
        bar.Grip.LayoutTransform = headerAbove ? new RotateTransform(90) : Transform.Identity;
        if (bar.Fold is { } fold)
        {
            // Point toward the panel's own edge when collapsing, back into the workspace when opening.
            fold.Chevron.RenderTransform = new RotateTransform((bar.Card == LeftPanel ? 180 : 0) + (folded ? 180 : 0));
            fold.Symbol.Visibility = folded ? Visibility.Visible : Visibility.Collapsed;
        }
        bar.Body.Visibility = folded ? Visibility.Collapsed : Visibility.Visible;
        bar.Card.Width = folded ? double.NaN : bar.Width;
        if (bar.Card == LeftPanel) LeftPanel.VerticalAlignment = folded || session?.Trying == true
            ? VerticalAlignment.Top : VerticalAlignment.Stretch;
        LabelBar(bar);
        PositionBar(bar);
    }

    private void LabelBar(FloatingBar bar)
    {
        if (bar.Fold is { } fold)
        {
            string tip = Loc.T(Folded(bar.Card) ? "ExpandBar" : "FoldBar") + " · " + Loc.T(bar.Label);
            fold.Toggle.ToolTip = tip;
            AutomationProperties.SetName(fold.Toggle, tip);
        }
        bar.Grip.ToolTip = Loc.T("DragBar");
        AutomationProperties.SetName(bar.Grip, Loc.T(bar.Label));
    }

    // Fractions of the remaining travel preserve edge alignment when a card changes size or DPI.
    public void MoveBar(Card card, double x, double y)
    {
        var bar = bars.Single(b => b.Card == card);
        var layout = LayoutOf(card);
        double width = Math.Max(1, Workspace.ActualWidth - card.ActualWidth - 16);
        double height = Math.Max(1, Workspace.ActualHeight - BarHeight(bar) - 16);
        settings.Panels[card.Name] = layout with { X = Math.Clamp((x - 8) / width, 0, 1), Y = Math.Clamp((y - 8) / height, 0, 1) };
        PositionBar(bar);
    }

    private double BarHeight(FloatingBar bar) => bar.Card == LeftPanel && !Folded(LeftPanel) && !session.Trying
        ? Math.Max(250, Workspace.ActualHeight - 100) : bar.Card.ActualHeight;

    private void PositionBar(FloatingBar bar)
    {
        var card = bar.Card;
        var layout = LayoutOf(card);
        var shift = (TranslateTransform)card.RenderTransform;
        bool moved = layout.X.HasValue && layout.Y.HasValue;
        if (card == LeftPanel) card.MaxHeight = moved && !Folded(card) && session?.Trying == false
            ? Math.Max(250, Workspace.ActualHeight - 100) : double.PositiveInfinity;
        if (!moved) { shift.X = shift.Y = 0; return; }
        if (!card.IsVisible || !card.IsArrangeValid) return;
        var origin = card.TranslatePoint(new Point(), Workspace);
        shift.X += 8 + Math.Clamp(layout.X!.Value, 0, 1) * Math.Max(0, Workspace.ActualWidth - card.ActualWidth - 16) - origin.X;
        shift.Y += 8 + Math.Clamp(layout.Y!.Value, 0, 1) * Math.Max(0, Workspace.ActualHeight - card.ActualHeight - 16) - origin.Y;
    }

    public void ResetBars()
    {
        settings.Panels.Clear();
        foreach (var bar in bars) ApplyBar(bar);
        settings.Save();
        if (fitted) Fit();
    }
}

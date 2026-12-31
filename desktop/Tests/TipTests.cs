using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Windows;

internal static partial class Program
{
    // 05-123: a tooltip is the editor's own: the name, its keys beside it, a note under them
    static void CheckTips()
    {
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        try
        {
            T Part<T>(string name) => (T)window.FindName(name);
            void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
            Settle();
            Tip Of(FrameworkElement element) => Tip.Of((string)element.ToolTip, element);

            Check(Of(Part<Button>("UndoButton")) is { Name: "Undo", Keys: "Ctrl+Z", Note: "" }, "tip: a command is its name and its keys");
            Check(Of(Part<RadioButton>("HandTool")) is { Name: "Hand", Keys: "H", Note: "Drag to move the view, or hold Space" }, "tip: a tool has its note apart");
            Check(Of(Part<RadioButton>("LogicMode")) is { Keys: "2", Note: "" } && Of(Part<Button>("TryButton")) is { Keys: "3", Note: "Esc to leave" }, "tip: the modes and Try name their keys");
            Check(Of(Part<Button>("ZoomInButton")).Keys == "Ctrl+=" && Of(Part<Button>("ZoomValue")).Keys == "Ctrl+0", "tip: the scale names its keys");

            var close = new Button { ToolTip = "Close (Esc)" };
            Tip.SetEndKeys(close, "Esc");
            Check(Of(close) is { Name: "Close", Keys: "Esc" }, "tip: the keys of a text in XAML");
            Check(Of(Part<Button>("LayerSearchButton")).Keys == "Ctrl+F" && Of(Part<Button>("LayerSearchNext")) is { Name: "Next", Keys: "Enter" } && Of(Part<Button>("LayerSearchPrevious")).Keys == "Shift+Enter", "tip: the search names its keys");
            Tip.Set(close, "Save", "Ctrl+S", "\nroom.jilo\nProject: room");
            Check(Of(close) is { Name: "Save", Keys: "Ctrl+S", Note: "room.jilo\nProject: room" }, "tip: a file's name stays as it is written");

            // What a project calls "(B)" is a name, and a tooltip set past Tip shows its own text
            var other = new Button { ToolTip = "Button (B) · two" };
            Check(Of(other) is { Name: "Button (B) · two", Keys: "", Note: "" }, "tip: a name with brackets stays whole");
            Tip.Set(other, "Undo", "Ctrl+Z");
            other.ToolTip = "Remove Undo";
            Check(Of(other) is { Name: "Remove Undo", Keys: "" }, "tip: old parts are not shown over a new text");

            Check(ToolTipService.GetInitialShowDelay(other) == 500 && ToolTipService.GetBetweenShowDelay(other) == 300, "tip: comes soon, and at once from one tool to the next");
            Check(Tip.GetSide(Part<RadioButton>("HandTool")) == TipSide.Above && Tip.GetSide(Part<Button>("ZoomInButton")) == TipSide.Above &&
                Tip.GetSide(Part<Button>("ArrangeMore")) == TipSide.Right && Tip.GetSide(Part<Button>("UndoButton")) == TipSide.Below, "tip: over the lower bars, beside the vertical one, under the upper ones");

            // Settings: how a tool works is not said until asked for, why it is dimmed is
            var hand = Of(Part<RadioButton>("HandTool"));
            Tip.Set(other, "Align left", rest: " · select a layer");
            Check(!AppSettings.Current.ToolNotes && hand.Shown is { Name: "Hand", Keys: "H", Note: "" } && Of(other).Shown.Note == "Select a layer" &&
                ((string)Part<RadioButton>("HandTool").ToolTip).EndsWith("hold Space", StringComparison.Ordinal), "tip: a tool is its name and its key; why it is dimmed is said");
            window.CommandOf("SettingsCommand").Run();
            Settle();
            var notes = Part<ToggleButton>("NotesSwitch");
            void Turn() { notes.IsChecked = notes.IsChecked != true; notes.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
            var last = Part<ToggleButton>("ReopenSwitch");
            var frame = Part<Border>("SettingsWindow");
            foreach (string language in new[] { "ru", "en" })
            {
                Loc.Instance.Language = language;
                Settle();
                Check(last.TranslatePoint(new(0, last.ActualHeight), frame).Y < frame.ActualHeight - 12, $"settings: General fits its window, {language}");
            }
            bool dots = AppSettings.Current.DottedGrid;
            Turn();
            Check(AppSettings.Current.ToolNotes && AppSettings.Load(AppSettings.DefaultPath).ToolNotes && hand.Shown.Note == hand.Note, "tip: Settings bring the descriptions, and they are kept");
            Turn();
            Check(!AppSettings.Current.ToolNotes && hand.Shown.Note == "" && AppSettings.Current.DottedGrid == dots, "tip: and take them away");
            window.ShowSettings(false);
            Settle();

            var style = (Style)window.FindResource(typeof(ToolTip));
            string before = Theme.Name;
            try
            {
                foreach (string theme in Theme.Names)
                {
                    Theme.Apply(theme);
                    foreach (var (name, above, note) in new[] { ("HandTool", true, false), ("HandTool", true, true), ("UndoButton", false, false) })
                    {
                        AppSettings.Current.ToolNotes = note;
                        var target = Part<FrameworkElement>(name);
                        var tip = new ToolTip { Style = style, PlacementTarget = target, Content = target.ToolTip, IsOpen = true };
                        Settle();
                        TextBlock Line(string part) => (TextBlock)tip.Template.FindName(part, tip);
                        var parts = Of(target).Shown;
                        Check(Line("Name").Text == parts.Name && Line("Keys").Text == parts.Keys && Line("Note").Text == parts.Note && Line("Note").IsVisible == note && Line("Keys").IsVisible, $"tip {theme} {name}: shows its parts: open {tip.IsOpen}, {Line("Name").Text} {Line("Keys").Text} {Line("Note").Text}, note seen {Line("Note").IsVisible}");
                        var card = (Border)VisualTreeHelper.GetParent(Line("Name").Parent is FrameworkElement row ? (DependencyObject)row.Parent : tip);
                        Color Colour(string key) => ((SolidColorBrush)window.FindResource(key)).Color;
                        Check(((SolidColorBrush)card.Background).Color == Colour("Panel2") && ((SolidColorBrush)Line("Name").Foreground).Color == Colour("Text") && ((SolidColorBrush)Line("Keys").Foreground).Color == Colour("Dim"),
                            $"tip {theme} {name}: the colours of the theme");
                        double scale = VisualTreeHelper.GetDpi(target).DpiScaleX;
                        Point Corner(FrameworkElement of, double x, double y) => of.PointToScreen(new(of.ActualWidth * x, of.ActualHeight * y));
                        double apart = Corner(card, 0.5, 0).X - Corner(target, 0.5, 0).X;
                        double gap = above ? Corner(target, 0, 0).Y - Corner(card, 0, 1).Y : Corner(card, 0, 0).Y - Corner(target, 0, 1).Y;
                        Check(Math.Abs(apart) < 2 && Math.Abs(gap / scale - 8) < 2, $"tip {theme} {name}: in the middle, 8 from the button: {apart} {gap / scale}");
                        tip.IsOpen = false;
                    }
                }
            }
            finally { Theme.Apply(before); AppSettings.Current.ToolNotes = false; }
        }
        finally { window.Close(); }
    }
}

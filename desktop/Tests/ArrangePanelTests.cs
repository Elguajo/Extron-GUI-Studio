using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-014: the arrange panel in a shown window. Its groups run, list and turn over their commands as Illustrator's
// toolbar groups; the panel attaches to the left panel, comes off it and remembers its place.
internal static partial class Program
{
    static void CheckArrangePanel()
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.HiddenTools.Clear();
        saved.Language = "en";
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        window.UpdateLayout();
        var w = window.Session;
        string untouched = w.Document.Serialize();
        T Part<T>(string name) => (T)window.FindName(name);
        var bar = Part<Card>("ArrangeBar");
        var left = Part<Card>("LeftPanel");
        var space = Part<FrameworkElement>("Workspace");
        Button alignX = Part<Button>("AlignXTool"), gaps = Part<Button>("SpaceTool"), order = Part<Button>("OrderTool"), more = Part<Button>("ArrangeMore");
        void Click(ButtonBase button) { button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); window.UpdateLayout(); }
        static MenuItem Item(Button button, string header) => button.ContextMenu.Items.Cast<MenuItem>().First(item => (string)item.Header == header);
        static void Choose(MenuItem item) => item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        string Order() => string.Join(",", w.Screen("home").Layers.Select(layer => layer.Key));
        Point At() { window.UpdateLayout(); return bar.TranslatePoint(new Point(), space); }

        // What can be run
        w.Select(null);
        Check(bar.IsVisible && !alignX.IsEnabled && !gaps.IsEnabled && !order.IsEnabled && (string)alignX.ToolTip == "Align left · select a layer",
            "arrange panel: nothing selected, the groups are off and say what they need");
        w.SelectMany(["mute", "volume"]);
        Check(alignX.IsEnabled && !gaps.IsEnabled && order.IsEnabled && (string)gaps.ToolTip == "Equal horizontal gaps · select three layers" &&
            (string)alignX.ToolTip == "Align left (Alt+A)", "arrange panel: two layers align and stack, gaps ask for a third");

        // Click runs the shown command, Alt+click only turns to the next, the list runs and leaves its choice on the button
        w.SelectMany(["title", "mute", "volume"]);
        Click(alignX);
        Check(w.RectOf("volume").X == 112 && w.RectOf("mute").X == 112 && w.Undo() && !w.CanUndo, "arrange panel: a click aligns, one undo step");
        window.PressArrange("GroupAlignX", ModifierKeys.Alt);
        Check(!w.CanUndo && (string)alignX.ToolTip == "Align horizontal centers (Alt+H)", "arrange panel: Alt+click shows the next command and moves nothing");
        window.PressArrange("GroupAlignX", ModifierKeys.Alt);
        window.PressArrange("GroupAlignX", ModifierKeys.Alt);
        Check((string)alignX.ToolTip == "Align left (Alt+A)", "arrange panel: Alt+click comes round to the first command");
        window.OpenArrange("GroupSpace");
        Check(gaps.ContextMenu.IsOpen && gaps.ContextMenu.Items.Count == 3 && Item(gaps, "Equal vertical gaps").InputGestureText == "Ctrl+Alt+V", "arrange panel: a group lists its commands with their keys");
        Choose(Item(gaps, "Equal vertical gaps"));
        gaps.ContextMenu.IsOpen = false;
        Check(w.RectOf("mute").Y == 171 && w.RectOf("volume").Y == 244 && (string)gaps.ToolTip == "Equal vertical gaps (Ctrl+Alt+V)" && w.Undo() && !w.CanUndo,
            "arrange panel: a command from the list runs and stays on the button");

        // Order: Illustrator's keys and the list
        w.Select("title");
        window.OpenArrange("GroupOrder");
        Choose(Item(order, "Bring to front"));
        Check(Order() == "card,mute,volume,title" && w.CanUndo && !w.CanReorder(true), "arrange panel: to the front");
        window.OpenArrange("GroupOrder");
        Check(!Item(order, "Bring to front").IsEnabled && !Item(order, "Bring forward").IsEnabled && Item(order, "Send to back").IsEnabled, "arrange panel: at the front only the way back is open");
        order.ContextMenu.IsOpen = false;
        Check(window.EditKey(Key.OemOpenBrackets, ModifierKeys.Control) && Order() == "card,mute,title,volume" &&
            window.EditKey(Key.OemOpenBrackets, ModifierKeys.Control | ModifierKeys.Shift) && Order() == "title,card,mute,volume" &&
            window.EditKey(Key.OemCloseBrackets, ModifierKeys.Control) && Order() == "card,title,mute,volume" &&
            window.EditKey(Key.OemCloseBrackets, ModifierKeys.Control | ModifierKeys.Shift) && Order() == "card,mute,volume,title",
            "Ctrl+[ and ] step a layer, with Shift it goes to the end");
        while (w.Undo()) { }
        Check(w.Document.Serialize() == untouched, "arrange panel: undo returns the document");

        // Attached: beside the left panel, at its top, along with its folding
        double Beside() => left.TranslatePoint(new Point(left.ActualWidth, 0), space).X + 8;
        Check(Math.Abs(At().X - Beside()) < 1 && At().Y == 12, "arrange panel: attached to the left panel's edge");
        var grip = Part<Thumb>("ArrangeGripThumb");
        var fold = (Button)((DockPanel)((DockPanel)left.Child).Children[0]).Children[0];
        Click(fold);
        Check(left.ActualWidth < 100 && Math.Abs(At().X - Beside()) < 1, "arrange panel: follows the left panel when it folds");
        Click(fold);
        Check(left.ActualWidth == 256 && Math.Abs(At().X - Beside()) < 1, "arrange panel: and when it opens");

        // Free: where it was let go, within the window, kept between runs
        window.MoveArrange(600, 300);
        var free = At();
        Check(Math.Abs(free.X - 600) <= 1 && Math.Abs(free.Y - 300) <= 1, "arrange panel: dragged away it is free");
        Click(fold);
        Check(At() == free, "arrange panel: free, it does not follow the left panel");
        Click(fold);
        saved.Save();
        Check(AppSettings.Load(AppSettings.DefaultPath).Panels["ArrangeBar"] is { X: > 0 and < 1, Y: > 0 and < 1 }, "arrange panel: its place is saved");
        window.MoveArrange(99999, 99999);
        var corner = At();
        Check(corner.X + bar.ActualWidth <= space.ActualWidth && corner.Y + bar.ActualHeight <= space.ActualHeight, "arrange panel: cannot leave the window");
        window.MoveArrange(-500, -500);
        Check(At() is { X: >= 0, Y: >= 0 }, "arrange panel: nor past the top left corner");
        window.MoveArrange(Beside() + 20, 200);
        Check(Math.Abs(At().X - Beside()) < 1 && Math.Abs(At().Y - 200) <= 1 && saved.Panels["ArrangeBar"].X is null, "arrange panel: near the edge it attaches at the height it has");
        window.MoveArrange(Beside() - 20, 20);
        Check(At().Y == 12 && saved.Panels["ArrangeBar"] is { X: null, Y: null }, "arrange panel: near the top it lines up with the left panel");
        window.MoveArrange(Beside() + 40, 200);
        Check(saved.Panels["ArrangeBar"].X is not null, "arrange panel: farther than 24 px it stays free");
        window.OpenArrangeMore();
        Choose(Item(more, "Attach to the sidebar"));
        more.ContextMenu.IsOpen = false;
        Check(At().Y == 12 && Math.Abs(At().X - Beside()) < 1, "arrange panel: the … menu attaches it");

        // Another size does not take the strip from under the mouse, or a double click on it would miss
        void Wider() { grip.RaiseEvent(new DragStartedEventArgs(0, 0)); grip.RaiseEvent(new DragCompletedEventArgs(0, 0, false)); }
        foreach (var place in new[] { new Point(600, 300), new Point(Beside(), 200) })
        {
            window.MoveArrange(place.X, place.Y);
            var held = At();
            Wider();
            var wider = At();
            Wider();
            Check(wider == held && At() == held, $"arrange panel: two columns and back leave its corner at {place.X}, {place.Y}");
        }
        window.ResetBars();
        window.UpdateLayout();

        // Columns and contents
        double tall = bar.ActualHeight, narrow = bar.ActualWidth;
        void Strip() => grip.RaiseEvent(new DragCompletedEventArgs(0, 0, false));
        grip.RaiseEvent(new DragStartedEventArgs(0, 0));
        Strip();
        window.UpdateLayout();
        Check(bar.ActualWidth > narrow && bar.ActualHeight < tall && AppSettings.Load(AppSettings.DefaultPath).Panels["ArrangeBar"].Wide, "arrange panel: a click on its strip gives two columns");
        window.OpenArrangeMore();
        var shown = Item(more, "Equal gaps");
        shown.IsChecked = false;
        Choose(shown);
        more.ContextMenu.IsOpen = false;
        Check(!gaps.IsVisible && AppSettings.Load(AppSettings.DefaultPath).HiddenTools is ["GroupSpace"], "arrange panel: the … menu takes a group off");
        window.ResetBars();
        window.UpdateLayout();
        Check(gaps.IsVisible && bar.ActualWidth == narrow && AppSettings.Load(AppSettings.DefaultPath) is { Panels.Count: 0, HiddenTools.Count: 0 }, "arrange panel: the reset returns its place, column and groups");

        // Only Design arranges; the bottom bar keeps its tools
        w.SetMode(EditorMode.Logic);
        Check(!bar.IsVisible && window.ToolBarShown, "Logic: the arrange panel is hidden, the bottom bar stays");
        w.SetMode(EditorMode.Design);
        Check(bar.IsVisible, "back in Design it is there");
        w.StartTry();
        Check(!bar.IsVisible, "Try: hidden");
        w.StopTry();
        Check(bar.IsVisible && w.Document.Serialize() == untouched, "after Try it is back, the document never changed");
        saved.Language = "en";
        window.Close();
    }
}

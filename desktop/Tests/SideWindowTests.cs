using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Extron.Studio.Core;
using Extron.Studio.Windows;

// 05-015: the side panels in windows of their own
internal static partial class Program
{
    static void CheckSideWindows()
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        saved.SideTab = null;
        saved.Toolbar = null;
        saved.Language = "en";
        string file = System.IO.Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json");
        EditorWindow Open()
        {
            var opened = new EditorWindow(file) { ShowActivated = false, ShowInTaskbar = false, Width = 1100, Height = 700, WindowStartupLocation = WindowStartupLocation.Manual, Left = 60, Top = 40 };
            opened.Show();
            opened.UpdateLayout();
            opened.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            return opened;
        }
        var window = Open();
        T Part<T>(string name) => (T)window.FindName(name);
        Card left = Part<Card>("LeftPanel"), right = Part<Card>("RightPanel");
        var space = Part<Grid>("Workspace");
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        static IEnumerable<T> Visuals<T>(DependencyObject at) where T : DependencyObject => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
            .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => Visuals<T>(child).Prepend(child)).OfType<T>();
        T Named<T>(DependencyObject root, string id) where T : DependencyObject => Visuals<T>(root).First(part => AutomationProperties.GetAutomationId(part) == id);
        Window? Of(Card card) => window.SideWindows.FirstOrDefault(own => ((Grid)own.Content).Children.Contains(card));
        static (int X, int Y, int Width, int Height) On(Window own)
        {
            GetWindowRect(new WindowInteropHelper(own).Handle, out var rect);
            return (rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        }
        Point Corner(Card card) => space.PointFromScreen(card.PointToScreen(new Point()));
        void Take(Card card, bool tab = false) { var at = Corner(card); window.StartSide(card.Name, new(at.X + 40, at.Y + 12), tab); }
        void Drag(Card card, Point to, bool tab = false) { Take(card, tab); window.DragSide(to); Settle(); }
        string untouched = window.Session.Document.Serialize();
        double wide = space.ActualWidth, tall = space.ActualHeight, field = Part<Border>("ControlStrip").ActualWidth;
        // Under the window's lower edge: a place past it on any screen
        Point past = new(300, tall + 120);

        (string, double, TextFormattingMode) Type(TextBox box) => (box.FontFamily.Source, box.FontSize, TextOptions.GetTextFormattingMode(box));
        window.Session.Select("open-audio");
        Settle();
        var type = Type(Visuals<TextBox>(right).First(box => box.IsVisible));
        window.Session.Select(null);
        Settle();

        // Off the Studio window
        Drag(right, past);
        Check(window.SideWindows.Count == 0 && window.OwnedWindows.Cast<Window>().Single() is { IsVisible: true, IsHitTestVisible: false } ghost && On(ghost).Width > 200, "own window: past the edge a blue place shows where it will stand");
        window.EndSide(cancel: true);
        Settle();
        Check(window.SideWindows.Count == 0 && right.Flat && right.Parent == space && !window.OwnedWindows.Cast<Window>().Any(one => one.IsVisible), "own window: the mouse taken away puts the panel back");
        Drag(right, past);
        window.EndSide();
        Settle();
        var own = Of(right)!;
        Check(window.SideWindows.Count == 1 && own is { IsVisible: true, ShowInTaskbar: false, Title: "Inspector — Extron GUI Studio" } && own.Owner == window && right.IsVisible, "own window: let go there the inspector has its window, which belongs to Studio's");
        Check(saved.Panels["RightPanel"] is { Own: true, Floating: false, Place: not null } && AppSettings.Load(AppSettings.DefaultPath).Panels["RightPanel"] == saved.Panels["RightPanel"], "own window: the place is saved");
        Check(right.ActualWidth == own.ActualWidth && right.ActualHeight == own.ActualHeight, "own window: the panel fills it");
        Check(Part<Border>("ControlStrip").ActualWidth > field + 200, "own window: the canvas gets the room");

        // It works there as before
        var session = window.Session;
        session.Select("open-audio");
        Settle();
        var fields = Visuals<TextBox>(right).Where(box => box.IsVisible).ToList();
        string x = session.RectOf("open-audio")!.X.ToString();
        Check(fields.Any(box => box.Text == x) && Type(fields[0]) == type, $"own window: the inspector follows the selection in the same type ({string.Join(",", fields.Select(box => box.Text))} {Type(fields[0])})");
        var input = fields.First(box => box.Text == x);
        Check(FieldEditor.GetCurrent(input) is { } editor && editor == FieldEditor.GetCurrent(window), "own window: its fields have the same editor");
        double view = window.View.Scale;
        void Press(Key key) => own.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(own)!, 0, key) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        Press(Key.Escape);
        Check(session.Selection is null, "own window: the keys reach the editor");
        window.ShowSettings(true);
        bool held = !((Grid)own.Content).IsHitTestVisible;
        window.ShowSettings(false);
        Check(held && ((Grid)own.Content).IsHitTestVisible, "own window: it waits while Settings is open");
        Check(((HwndSource)PresentationSource.FromVisual(own)!).RestoreFocusMode == RestoreFocusMode.None && Keyboard.DefaultRestoreFocusMode == RestoreFocusMode.Auto,
            "own window: the keys do not return to a field left before");

        // Moved by the head, folded
        var stood = On(own);
        Drag(right, new(Corner(right).X + 70, Corner(right).Y + 42));
        window.EndSide();
        Settle();
        double scale = VisualTreeHelper.GetDpi(own).DpiScaleX;
        var moved = On(own);
        Check(Math.Abs(moved.X - stood.X - 30 * scale) <= 1 && Math.Abs(moved.Y - stood.Y - 30 * scale) <= 1 && (moved.Width, moved.Height) == (stood.Width, stood.Height) &&
            saved.Panels["RightPanel"].Place == new WindowPlace(moved.X, moved.Y, moved.Width, moved.Height), "own window: the head takes the window along, the new place is saved");
        // Beside the Studio window it stays in sight behind Settings, on it it would cover them
        void Cover(Point to, bool seen, string name)
        {
            Drag(right, to);
            window.EndSide();
            Settle();
            var at = On(own);
            window.ShowSettings(true);
            bool visible = own.IsVisible;
            window.ShowSettings(false);
            Settle();
            Check(visible == seen && own.IsVisible && On(own) == at, $"own window: {name} ({visible})");
        }
        Cover(new(wide + 60, 200), true, "beside the Studio window Settings leaves it in sight");
        // From here on it stands on the Studio window: on a small screen the places beside it are off the monitor
        Cover(new(wide / 2, tall / 2), false, "on the Studio window it makes room for Settings, then is back");
        moved = On(own);
        window.CommandOf("InspectorBar").Run();
        Settle();
        Check(On(own) is var head && head.Height == (int)Math.Round(28 * scale) && head.Width == moved.Width && own.IsVisible, $"own window: it folds to its head ({On(own)}, {scale}, {saved.Panels["RightPanel"].Folded}, card {right.ActualHeight})");
        window.CommandOf("InspectorBar").Run();
        Settle();
        Check(On(own) == moved, "own window: and opens as high as it was");

        // Away with the panels
        void Away(string command, string name)
        {
            window.CommandOf(command).Run();
            Settle();
            bool away = !own.IsVisible;
            window.CommandOf(command).Run();
            Settle();
            Check(away && own.IsVisible && On(own) == moved, "own window: " + name);
        }
        Away("TryCommand", "away in Try, then where it was");
        Away("CanvasOnly", "away with the canvas alone");
        window.ShowWelcome();
        Settle();
        Check(!own.IsVisible, "own window: away on the home page");
        window.ShowTab(window.Projects[0]);
        Settle();
        Check(own.IsVisible, "own window: back with the project");

        // Tabs in one window
        window.JoinSide("LeftPanel");
        Settle();
        own = Of(left)!;
        Check(window.SideWindows.Count == 1 && Of(right) == own && left.IsVisible && !right.IsVisible && own.Title.StartsWith("Pages and layers", StringComparison.Ordinal), "own window: the other panel joins it as a tab");
        window.ShowSide("RightPanel");
        Settle();
        Check(right.IsVisible && !left.IsVisible && own.Title.StartsWith("Inspector", StringComparison.Ordinal) && On(own) == moved, "own window: a tab shows its panel in the same place");
        Drag(right, new(Corner(right).X + 60, Corner(right).Y + 60), tab: true);
        window.EndSide();
        Settle();
        Check(saved.SideTab == "RightPanel" && Of(right) == own && On(own) == moved, "own window: a tab let go on its own window stays");
        Drag(right, new(-60, 200), tab: true);  // past the other edge: at the lower one stands their window
        window.EndSide();
        Settle();
        Check(saved.SideTab is null && window.SideWindows.Count == 2 && Of(left) != Of(right) && left.IsVisible && right.IsVisible, "own window: a tab pulled off gets a window of its own, the other stays");
        window.DetachSide("LeftPanel", false);
        Settle();

        // Back
        own = Of(right)!;
        Drag(right, new(wide - 5, 200));
        Check(Named<Border>(space, "DockZone").IsVisible, "own window: at the Studio window's edge the zone shows the place");
        window.EndSide();
        Settle();
        Check(window.SideWindows.Count == 0 && right.Parent == space && right.Flat && Math.Abs(Corner(right).X - wide + right.ActualWidth) < 1 && Part<Border>("ControlStrip").ActualWidth == field, "own window: let go there it is docked, its window is gone");
        window.CommandOf("InspectorWindow").Run();
        Settle();
        own = Of(right)!;
        Check(window.CommandOf("InspectorWindow").On!() && own.IsVisible, "own window: the command opens it where it was last");
        Named<Button>(right, "RightPanelBack").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        Settle();
        Check(window.SideWindows.Count == 0 && right.Parent == space && !Named<Button>(right, "RightPanelBack").IsVisible, "own window: its button puts the panel back");
        window.CommandOf("InspectorWindow").Run();
        Settle();
        Of(right)!.Close();
        Settle();
        Check(window.SideWindows.Count == 0 && right.Parent == space && right.IsVisible, "own window: closed, the panel goes back to its side");
        window.CommandOf("LayersWindow").Run();
        window.CommandOf("DetachLayers").Run();
        Settle();
        Check(window.SideWindows.Count == 0 && !left.Flat && saved.Panels["LeftPanel"] is { Floating: true, Own: false }, "own window: Detach brings it over the canvas");
        window.ResetBars();
        window.CommandOf("LayersWindow").Run();
        window.CommandOf("InspectorWindow").Run();
        Settle();
        Check(window.SideWindows.Count == 2 && Part<Border>("ControlStrip").ActualWidth == wide, "own window: both, the canvas has the whole width");
        window.ResetBars();
        Settle();
        Check(window.SideWindows.Count == 0 && left.Parent == space && right.Parent == space && saved.Panels.Count == 0, "own window: reset brings both back");
        Check(window.Session.Document.Serialize() == untouched, "own window: the project is not touched");

        // The next start, and a monitor that is gone
        window.CommandOf("InspectorWindow").Run();
        Settle();
        var last = On(Of(right)!);
        window.Close();
        Check(saved.Panels["RightPanel"].Own, "own window: closing Studio does not dock the panel");
        window = Open();
        (left, right, space) = (Part<Card>("LeftPanel"), Part<Card>("RightPanel"), Part<Grid>("Workspace"));
        Check(Of(right) is { IsVisible: true } again && On(again) == last, "own window: the next start opens it there");
        window.Close();
        saved.Panels["RightPanel"] = saved.Panels["RightPanel"] with { Place = new(-30000, -30000, 400, 500) };
        window = Open();
        right = Part<Card>("RightPanel");
        var area = SystemParameters.WorkArea;
        double main = VisualTreeHelper.GetDpi(window).DpiScaleX;
        Check(On(Of(right)!) is { Width: 400, Height: 500 } back && back.X >= area.X * main - 1 && back.Y >= area.Y * main - 1 && back.X + back.Width <= area.Right * main + 1, "own window: a monitor that is gone, it opens on the one there is");
        // Windows says that the monitors changed: the window looks for its place again
        SetWindowPos(new WindowInteropHelper(Of(right)!).Handle, 0, -30000, -30000, 0, 0, 1 | 4 | 16);
        SendMessage(new WindowInteropHelper(Of(right)!).Handle, 0x007E, 0, 0);
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Check(On(Of(right)!).X >= area.X * main - 1, "own window: the monitors change, it stays in reach");
        // Another scale: Windows sizes the window, the panel is drawn anew
        own = Of(right)!;
        ChangeDpi(own, 192);
        Check(VisualTreeHelper.GetDpi(right).DpiScaleX == 2 && VisualTreeHelper.GetDpi(space = Part<Grid>("Workspace")).DpiScaleX == main && right.ActualWidth == own.ActualWidth, "own window: it has the scale of its own monitor");
        window.ResetBars();
        window.Close();
    }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out NativeRect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, int flags);
}

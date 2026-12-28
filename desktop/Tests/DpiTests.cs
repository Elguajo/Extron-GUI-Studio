using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Editor.Core.Panels;
using Editor.Windows;

// 05-032: the editor draws itself at the scale of the monitor its window is on. One monitor is enough here: Windows'
// message about a new scale (WM_DPICHANGED) is sent to the window as Windows sends it between two monitors.
internal static partial class Program
{
    static void CheckDpi()
    {
        var studio = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, typeof(EditorWindow).Assembly.GetName().Name + ".exe"));
        Check(studio.AsSpan().IndexOf(Encoding.UTF8.GetBytes(">PerMonitorV2, PerMonitor</dpiAwareness>")) > 0,
            "DPI: the editor tells Windows it handles each monitor's scale");

        // The canvas alone, in a window without a frame: its size in WPF units stays the same between the scales
        var surface = new SkiaSurface();
        var plain = new Window { Content = surface, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowActivated = false, ShowInTaskbar = false, Left = 0, Top = 0, Width = 240, Height = 160 };
        plain.Show();
        var handle = new WindowInteropHelper(plain).Handle;
        Check(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(handle), -4), "DPI: the checks run at each monitor's scale, as the editor does");
        ChangeDpi(plain, 96);
        var scales = new List<float>();
        surface.Paint += canvas => scales.Add(canvas.TotalMatrix.ScaleX);
        var before = (surface.ActualWidth, surface.ActualHeight);
        ChangeDpi(plain, 144);
        Check(before == (surface.ActualWidth, surface.ActualHeight) && scales is [.., 1.5f],
            $"DPI: the canvas of the same size is drawn again at the new scale ({before.ActualWidth:0.##} and {surface.ActualWidth:0.##}, {string.Join(' ', scales)})");
        plain.Close();

        // 960 × 600 at 250 % is larger than most screens: the window could not be made to fit
        foreach (var window in new Window[] { new EditorWindow() })
        {
            string name = window.GetType().Name;
            window.ShowActivated = window.ShowInTaskbar = false;
            var smallest = (window.MinWidth, window.MinHeight);
            window.Show();
            ChangeDpi(window, 240);
            var screen = WorkArea(window);
            Check(window.MinWidth * 2.5 <= screen.Width && window.MinHeight * 2.5 <= screen.Height,
                $"DPI: {name} can be made to fit the screen at 250 % ({window.MinWidth:0}×{window.MinHeight:0}, screen {screen.Width / 2.5:0}×{screen.Height / 2.5:0})");
            ChangeDpi(window, 96);
            // Up to a pixel: the window's size is whole pixels at each scale
            Check(Math.Abs(window.MinWidth - Math.Min(smallest.MinWidth, window.Width)) <= 1 &&
                Math.Abs(window.MinHeight - Math.Min(smallest.MinHeight, window.Height)) <= 1,
                $"DPI: {name} at 100 % again has its smallest size, but does not grow to it by itself ({window.MinWidth:0}×{window.MinHeight:0})");
            window.Close();
        }
        CheckSeams();
    }

    // 05-053: the canvas lies under the docked panels and must not show between them, nor through their lines. The
    // field is painted magenta here, which no panel has.
    static void CheckSeams()
    {
        var saved = AppSettings.Current;
        saved.Panels.Clear();
        var window = new EditorWindow { ShowActivated = false, ShowInTaskbar = false, Width = 1280, Height = 700 };
        window.Show();
        try
        {
            window.Icon = null;  // the edition's icon has colours of its own, among them the one looked for
            var root = (FrameworkElement)window.Content;
            var space = (Grid)window.FindName("Workspace");
            ((UIElement)window.FindName("Surface")).Visibility = Visibility.Hidden;
            space.Background = Brushes.Magenta;
            // What lies under the strips above and below the field: the top bar, the Control Panel, the status line
            ((Grid)window.FindName("TopRoot")).Background = Brushes.Magenta;
            FrameworkElement strip = (FrameworkElement)window.FindName("ControlStrip"), status = (FrameworkElement)window.FindName("StatusLine");
            Check(strip.IsVisible && status.IsVisible, "seams: the Control Panel and the status line are shown");
            var wrong = new List<string>();
            var lines = new List<string>();
            var ends = new List<string>();
            FrameworkElement pages = (FrameworkElement)window.FindName("LeftPanel"), tabs = (FrameworkElement)window.FindName("TopTabs");
            foreach (string theme in new[] { "dark", "light" })
                foreach (var (side, together) in new[] { (DockSide.Left, false), (DockSide.Right, false), (DockSide.Left, true), (DockSide.Right, true) })
                    foreach (int dpi in new[] { 96, 101, 120, 130, 144, 168 })  // 101 and 130: scales set by hand
                    {
                        Theme.Apply(theme);
                        window.DetachSide("LeftPanel", false, together ? side : DockSide.Left);
                        window.DetachSide("RightPanel", false, together ? side : DockSide.Right);
                        window.DetachArrange(false, side);
                        ChangeDpi(window, dpi);
                        window.UpdateLayout();
                        double scale = dpi / 96.0;
                        var picture = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth * scale), (int)Math.Ceiling(root.ActualHeight * scale), dpi, dpi, PixelFormats.Pbgra32);
                        picture.Render(root);
                        // Under the Toolbar's buttons and above the floating bar at the bottom
                        int row = (int)(space.TranslatePoint(new Point(0, space.ActualHeight * 0.75), root).Y * scale);
                        var line = new byte[picture.PixelWidth * 4];
                        picture.CopyPixels(new Int32Rect(0, row, picture.PixelWidth, 1), line, line.Length, 0);
                        // Magenta has no green: over a grey panel it takes the green below the red
                        bool Through(int x) => line[x * 4 + 2] - line[x * 4 + 1] > 6;
                        bool Field(int x) => line[x * 4 + 2] > 250 && line[x * 4 + 1] < 5;
                        var seen = Enumerable.Range(0, picture.PixelWidth).Where(Through).ToList();
                        var field = seen.Where(Field).ToList();
                        var seams = seen.Except(field).ToList();
                        // On GitHub's 1024-pixel screen only 33 pixels of the canvas are left between the panels at 175 %
                        if (field.Count < 10 || field[^1] - field[0] != field.Count - 1 || seams.Count > 0)
                            wrong.Add($"{theme}, {(together ? "all" : "Toolbar")} at the {side}, {scale:0%}: pixels {string.Join(' ', seams.Take(6))}");

                        // Every row outside the field, the whole width of the window
                        double top = strip.TranslatePoint(new Point(0, strip.ActualHeight), root).Y * scale, end = status.TranslatePoint(new Point(), root).Y * scale;
                        var all = new byte[picture.PixelWidth * picture.PixelHeight * 4];
                        picture.CopyPixels(all, picture.PixelWidth * 4, 0);
                        bool Tinted(int x, int y) => (y * picture.PixelWidth + x) * 4 is var at && all[at + 2] - all[at + 1] > 6 && all[at] - all[at + 1] > 6;
                        // The last row may be cut by the picture's own edge
                        var rows = Enumerable.Range(0, (int)(root.ActualHeight * scale)).Where(y => (y < Math.Floor(top + 0.01) || y >= Math.Ceiling(end - 0.01))
                            && Enumerable.Range(0, picture.PixelWidth).Count(x => Tinted(x, y)) > 20).ToList();
                        if (rows.Count > 0) lines.Add($"{theme}, {side}, {scale:0%}: rows {string.Join(' ', rows.Take(6))}");

                        // The left panel's line goes on up beside the project tabs, to the top of the window. From the
                        // end of the row to the window's edge the bar is as dark as the row and has no line
                        if (together) continue;
                        int Color(int x) => BitConverter.ToInt32(all, ((int)(2 * scale) * picture.PixelWidth + x) * 4);  // above the search button
                        int thick = (int)Math.Round(scale);
                        int left = (int)Math.Round(pages.TranslatePoint(new Point(pages.ActualWidth, 0), root).X * scale) - thick;
                        int right = (int)Math.Round(tabs.TranslatePoint(new Point(tabs.ActualWidth, 0), root).X * scale) - 3 * thick;
                        bool dark = Color(right) != Color(left - 3 * thick) && Enumerable.Range(right, (int)(root.ActualWidth * scale) - 1 - right).All(x => Color(x) == Color(right));
                        // A pixel of each side's neighbours with the line between them
                        bool Lined(int x) => Enumerable.Range(x, thick).All(at => Color(at) == Color(left)) && Color(x - 1) != Color(left) && Color(x + thick) != Color(left);
                        string Row(int x) => string.Join(' ', Enumerable.Range(x - 1, thick + 2).Select(at => $"{Color(at):X8}"));
                        if (!Lined(left) || !dark) ends.Add($"{theme}, {scale:0%}: left {Row(left)}, right {Row(right)}");
                    }
            Check(wrong.Count == 0, $"seams: the canvas does not show between the docked panels at any scale, in both themes {string.Join("; ", wrong)}");
            Check(lines.Count == 0, $"seams: nothing shows through the lines of the top bar, the Control Panel and the status line {string.Join("; ", lines)}");
            Check(ends.Count == 0, $"seams: the row of tabs starts with a line and is one dark field to the end of the window {string.Join("; ", ends)}");
        }
        finally
        {
            Theme.Apply(Theme.Default);
            window.ResetBars();
            window.Close();
        }
    }

    // What Windows sends when the window comes to a monitor with another scale: the scale and the same size at it
    static void ChangeDpi(Window window, int dpi)
    {
        double scale = dpi / 96.0;
        var rect = new NativeRect { Right = (int)Math.Round(window.Width * scale), Bottom = (int)Math.Round(window.Height * scale) };
        SendMessage(new WindowInteropHelper(window).Handle, 0x02E0, dpi | (dpi << 16), ref rect);
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }

    static Size WorkArea(Window window)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        GetMonitorInfo(MonitorFromWindow(new WindowInteropHelper(window).Handle, 2), ref info);
        return new(info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public NativeRect Monitor, Work; public int Flags; }

    [DllImport("user32.dll")] private static extern nint SendMessage(nint window, int message, nint wide, ref NativeRect rect);
    [DllImport("user32.dll")] private static extern nint GetWindowDpiAwarenessContext(nint window);
    [DllImport("user32.dll")] private static extern bool AreDpiAwarenessContextsEqual(nint a, nint b);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}

using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Extron.Studio.Windows;

// 05-032: Studio draws itself at the scale of the monitor its window is on. One monitor is enough here: Windows'
// message about a new scale (WM_DPICHANGED) is sent to the window as Windows sends it between two monitors.
internal static partial class Program
{
    static void CheckDpi()
    {
        var studio = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Extron.Studio.exe"));
        Check(studio.AsSpan().IndexOf(Encoding.UTF8.GetBytes(">PerMonitorV2, PerMonitor</dpiAwareness>")) > 0,
            "DPI: Studio tells Windows it handles each monitor's scale");

        // The canvas alone, in a window without a frame: its size in WPF units stays the same between the scales
        var surface = new SkiaSurface();
        var plain = new Window { Content = surface, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowActivated = false, ShowInTaskbar = false, Left = 0, Top = 0, Width = 240, Height = 160 };
        plain.Show();
        var handle = new WindowInteropHelper(plain).Handle;
        Check(AreDpiAwarenessContextsEqual(GetWindowDpiAwarenessContext(handle), -4), "DPI: the checks run at each monitor's scale, as Studio does");
        ChangeDpi(plain, 96);
        var scales = new List<float>();
        surface.Paint += canvas => scales.Add(canvas.TotalMatrix.ScaleX);
        var before = (surface.ActualWidth, surface.ActualHeight);
        ChangeDpi(plain, 144);
        Check(before == (surface.ActualWidth, surface.ActualHeight) && scales is [.., 1.5f],
            $"DPI: the canvas of the same size is drawn again at the new scale ({before.ActualWidth:0.##} and {surface.ActualWidth:0.##}, {string.Join(' ', scales)})");
        plain.Close();

        // 960 × 600 at 250 % is larger than most screens: the window could not be made to fit
        foreach (var window in new Window[] { new EditorWindow(), new ExportWindow() })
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

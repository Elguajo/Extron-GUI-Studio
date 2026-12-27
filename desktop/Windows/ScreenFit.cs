using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Extron.Studio.Windows;

// Keeps a window within its screen. 1440 × 900 does not fit a laptop's work area at 125–150 %: the title bar with its
// buttons went above the screen. A window takes at most the work area less a margin. Its smallest size follows
// the monitor it is on: 960 × 600 is 1920 × 1200 pixels at 200 % and would not fit a Full HD screen there.
internal sealed class ScreenFit
{
    private const double Margin = 48;
    private readonly Window window;
    private readonly Size smallest;

    // After InitializeComponent: the sizes from XAML are what the window wants
    public static void Attach(Window window) => _ = new ScreenFit(window);

    private ScreenFit(Window window)
    {
        this.window = window;
        smallest = new(window.MinWidth, window.MinHeight);
        var main = SystemParameters.WorkArea;
        Shrink(main.Size);  // the monitor is not known yet: the main one, as before there were others
        window.SourceInitialized += (_, _) =>
        {
            var area = WorkArea(System.Windows.Media.VisualTreeHelper.GetDpi(window));
            if (Math.Abs(area.Width - main.Width) < 1 && Math.Abs(area.Height - main.Height) < 1) return;
            var before = (window.Width, window.Height);
            Shrink(area.Size);
            if (before == (window.Width, window.Height) || window.WindowStartupLocation == WindowStartupLocation.Manual) return;
            window.Left = area.Left + (area.Width - window.Width) / 2;
            window.Top = area.Top + (area.Height - window.Height) / 2;
        };
        // Windows gives the window the same size at the new scale. Only the limit changes here: resizing a window
        // under the mouse could send it back to the monitor it is being dragged from.
        window.DpiChanged += (_, e) => Limit(WorkArea(e.NewDpi).Size);
    }

    // Windows makes a maximized window larger than the screen by its frame. With the caption drawn by the window itself
    // (05-034) that part is content and would be cut off: the content steps back by it.
    public static void KeepInside(Window window, FrameworkElement content)
    {
        void Fit() => content.Margin = window.WindowState == WindowState.Maximized ? Overhang(window) : default;
        window.StateChanged += (_, _) => Fit();
        window.SizeChanged += (_, _) => Fit();
        window.LocationChanged += (_, _) => { if (window.WindowState == WindowState.Maximized) Fit(); };
        window.DpiChanged += (_, _) => Fit();
    }

    private static Thickness Overhang(Window window)
    {
        nint handle = new WindowInteropHelper(window).Handle;
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (handle == 0 || !GetWindowRect(handle, out var rect) || !GetMonitorInfo(MonitorFromWindow(handle, 2), ref info)) return default;
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(window);
        var work = info.Work;
        return new(Math.Max(0, work.Left - rect.Left) / dpi.DpiScaleX, Math.Max(0, work.Top - rect.Top) / dpi.DpiScaleY,
            Math.Max(0, rect.Right - work.Right) / dpi.DpiScaleX, Math.Max(0, rect.Bottom - work.Bottom) / dpi.DpiScaleY);
    }

    private void Shrink(Size area)
    {
        window.Width = Math.Min(window.Width, area.Width - Margin);
        window.Height = Math.Min(window.Height, area.Height - Margin);
        Limit(area);
    }

    private void Limit(Size area)
    {
        window.MinWidth = Math.Min(smallest.Width, Math.Min(window.Width, area.Width - Margin));
        window.MinHeight = Math.Min(smallest.Height, Math.Min(window.Height, area.Height - Margin));
    }

    // The work area of the monitor with most of the window, in WPF units at this scale
    private Rect WorkArea(DpiScale dpi)
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        const int nearest = 2;  // MONITOR_DEFAULTTONEAREST
        if (!GetMonitorInfo(MonitorFromWindow(new WindowInteropHelper(window).Handle, nearest), ref info)) return SystemParameters.WorkArea;
        var work = info.Work;
        return new(work.Left / dpi.DpiScaleX, work.Top / dpi.DpiScaleY,
            (work.Right - work.Left) / dpi.DpiScaleX, (work.Bottom - work.Top) / dpi.DpiScaleY);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public ScreenRect Monitor, Work; public int Flags; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out ScreenRect rect);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint window, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
}

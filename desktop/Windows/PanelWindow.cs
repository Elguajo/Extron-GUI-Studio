using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Extron.Studio.Core;

namespace Extron.Studio.Windows;

// The window a side panel has to itself, for another monitor (05-015). It belongs to the editor's window: above it, away and
// closed with it, not on the taskbar. The panel's own head moves it; Windows resizes it by the edges.
internal sealed class PanelWindow : Window
{
    private const int ExitSizeMove = 0x0232, DisplayChange = 0x007E;

    public Grid Room { get; } = new() { UseLayoutRounding = true };
    public bool Folded { get; set; }
    public double Scale => VisualTreeHelper.GetDpi(this).DpiScaleX;
    public WindowPlace Place => Screens.PlaceOf(this);

    public event Action? Resized;          // by the user, or moved by the keys
    public event Action? MonitorsChanged;
    public event Action? Returned;         // closed: the panel goes back
    private bool released;

    public PanelWindow(Window owner)
    {
        Owner = owner;
        Icon = owner.Icon;
        // Without a caption: with one Windows lets no window be as low as a folded panel
        (WindowStyle, ShowInTaskbar, ShowActivated, WindowStartupLocation) = (WindowStyle.None, false, false, WindowStartupLocation.Manual);
        // The styles, the font and the text's look the panel had inside the editor's window
        Resources = owner.Resources;
        (FontFamily, FontSize) = (owner.FontFamily, owner.FontSize);
        TextOptions.SetTextFormattingMode(this, TextOptions.GetTextFormattingMode(owner));
        SetResourceReference(BackgroundProperty, "Panel");
        SetResourceReference(ForegroundProperty, "Text");
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new(4), GlassFrameThickness = new(0, 0, 0, 1), CornerRadius = default, UseAeroCaptionButtons = false });
        Content = Room;
        // Away it would have no way back: nothing on the taskbar stands for it
        StateChanged += (_, _) => { if (WindowState != WindowState.Normal) WindowState = WindowState.Normal; };
        // The keys do not go back to a field typed into before: clicked elsewhere, or behind the other tab, it would take
        // Ctrl+Z for its own text. WPF reads this as it makes the window.
        FocusVisualStyle = null;
        var usual = Keyboard.DefaultRestoreFocusMode;
        Keyboard.DefaultRestoreFocusMode = RestoreFocusMode.None;
        try { HwndSource.FromHwnd(new WindowInteropHelper(this).EnsureHandle())!.AddHook(Hook); }
        finally { Keyboard.DefaultRestoreFocusMode = usual; }
    }

    // On another monitor Windows changes the size by its scale: first the place, then the size
    public void Stand(WindowPlace place, double leastWidth, double least, double head)
    {
        Screens.Put(this, place, size: false);
        (MinWidth, MinHeight, MaxHeight) = (leastWidth, Folded ? head : least, Folded ? head : double.PositiveInfinity);
        Screens.Put(this, Folded ? place with { Height = (int)Math.Round(head * Scale) } : place, size: true);
    }

    public void MoveTo(Point corner) => Screens.Put(this, new((int)Math.Round(corner.X), (int)Math.Round(corner.Y), 0, 0), size: false);

    public void Release()
    {
        released = true;
        Close();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (released) return;
        e.Cancel = true;
        Dispatcher.BeginInvoke(() => Returned?.Invoke());  // a window that is closing cannot be closed
    }

    private nint Hook(nint window, int message, nint wide, nint data, ref bool handled)
    {
        if (message == ExitSizeMove) Resized?.Invoke();
        // Windows moves the windows of a monitor that is gone by itself, a little later
        else if (message == DisplayChange) Dispatcher.BeginInvoke(() => { if (!released) MonitorsChanged?.Invoke(); }, System.Windows.Threading.DispatcherPriority.Background);
        return 0;
    }
}

// The blue place past the window's edge, where a panel let go will have its window
internal sealed class ScreenGhost : Window
{
    public ScreenGhost(Window owner)
    {
        Owner = owner;
        Resources = owner.Resources;
        (WindowStyle, AllowsTransparency, ShowInTaskbar, ShowActivated, IsHitTestVisible, ResizeMode) = (WindowStyle.None, true, false, false, false, ResizeMode.NoResize);
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = Brushes.Transparent;
        var place = new Border { BorderThickness = new(3) };
        place.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        place.SetResourceReference(Border.BorderBrushProperty, "Accent");
        Content = place;
        new WindowInteropHelper(this).EnsureHandle();
    }

    public void Stand(WindowPlace place)
    {
        Screens.Put(this, place, size: false);
        Screens.Put(this, place, size: true);
        if (!IsVisible) Show();
    }
}

// The monitors and the windows on them, in the screens' pixels
internal static class Screens
{
    public static IReadOnlyList<WindowPlace> Areas()
    {
        var areas = new List<WindowPlace>();
        EnumDisplayMonitors(0, 0, (nint monitor, nint _, ref ScreenRect _, nint _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (GetMonitorInfo(monitor, ref info)) areas.Add(info.Work.Place);
            return true;
        }, 0);
        return areas;
    }

    // The scale of the monitor under the point
    public static double ScaleAt(Point at) =>
        GetDpiForMonitor(MonitorFromPoint(new() { X = (int)at.X, Y = (int)at.Y }, 2), 0, out int dpi, out _) == 0 ? dpi / 96.0 : 1;

    public static Point Mouse => GetCursorPos(out var at) ? new(at.X, at.Y) : default;

    public static WindowPlace PlaceOf(Window window) => GetWindowRect(new WindowInteropHelper(window).Handle, out var rect) ? rect.Place : new(0, 0, 0, 0);

    public static void Put(Window window, WindowPlace place, bool size)
    {
        const int noSize = 1, noOrder = 4, noActivate = 16;
        SetWindowPos(new WindowInteropHelper(window).Handle, 0, place.Left, place.Top, place.Width, place.Height, noOrder | noActivate | (size ? 0 : noSize));
    }

    [StructLayout(LayoutKind.Sequential)] private struct ScreenPoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenRect
    {
        public int Left, Top, Right, Bottom;
        public readonly WindowPlace Place => new(Left, Top, Right - Left, Bottom - Top);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public ScreenRect Monitor, Work; public int Flags; }

    private delegate bool MonitorFound(nint monitor, nint context, ref ScreenRect rect, nint data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint context, nint clip, MonitorFound found, nint data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(ScreenPoint at, int flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint monitor, int type, out int x, out int y);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out ScreenPoint at);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint window, out ScreenRect rect);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, int flags);
}

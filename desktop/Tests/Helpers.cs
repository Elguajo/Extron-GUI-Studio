using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Jilo.Studio.Core;
using Jilo.Studio.Windows;
using Jilo.Studio.Canvas;
using SkiaSharp;
internal static partial class Program
{
    static void ChangeDpi(Window window, int dpi)
    {
        double scale = dpi / 96.0;
        var rect = new NativeRect { Right = (int)Math.Round(window.Width * scale), Bottom = (int)Math.Round(window.Height * scale) };
        SendMessage(new WindowInteropHelper(window).Handle, 0x02E0, dpi | (dpi << 16), ref rect);
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern nint SendMessage(nint window, int message, nint wide, ref NativeRect rect);
    static SKBitmap Render(EditorSession session, EditorMode mode, int width = 1280, int height = 800, Camera? camera = null, bool dots = false)
    {
        var bitmap = new SKBitmap(width, height);
        using var canvas = new SKCanvas(bitmap);
        camera ??= mode == EditorMode.Logic && !session.Trying
            ? SceneLayout.Fit(session, width, height, new Insets(0, 0, 0, 0))
            : new Camera(1, 0, 0);
        CanvasRenderer.Draw(canvas, session, camera.Value, null, dots);
        return bitmap;
    }
}

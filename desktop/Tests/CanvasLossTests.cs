using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Extron.Studio.Windows;
using OpenTK.Graphics.Wgl;
using SkiaSharp;

// 05-050: after sleep the graphics card may have dropped the canvas, without an error. The loss here is real for the
// canvas under test only: its surface is taken away from OpenGL, as a driver reset does for the whole computer.
internal static partial class Program
{
    static void CheckCanvasLoss()
    {
        var surface = new SkiaSurface();
        var color = SKColors.Orange;
        surface.Paint += canvas => canvas.Clear(color);
        var window = new Window { Content = surface, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
            ShowActivated = false, ShowInTaskbar = false, Left = 0, Top = 0, Width = 240, Height = 160 };
        window.Show();
        Settle(window);
        if (surface.Backend != "gpu")
        {
            Console.WriteLine($"SKIP canvas loss: no GPU canvas here ({surface.FallbackReason})");
            window.Close();
            return;
        }
        Check(Shown(surface) == color && surface.Renewals == 0, "canvas loss: the GPU canvas shows its frame");
        Check(Field(surface.Child, "deviceState") is Func<int> state && state() >= 0,
            "canvas loss: the state of the canvas's Direct3D device can be read");

        // Every later frame would be lost: the old picture, or black after sleep, stayed on the screen
        BreakSurface(surface);
        color = SKColors.Green;
        surface.Invalidate();
        Settle(window);
        Check(Shown(surface) == color && surface is { Backend: "gpu", Renewals: 1 },
            $"canvas loss: the next frame brings the picture back on the GPU ({surface.RenewalReason})");
        var renewed = surface.Child;
        color = SKColors.Blue;
        surface.Invalidate();
        Settle(window);
        Check(Shown(surface) == color && surface.Child == renewed, "canvas loss: later frames use the new canvas");

        // Nobody moves the mouse after sleep: the screen coming on is enough
        BreakSurface(surface);
        color = SKColors.Purple;
        SendDisplay(window, 1);
        Settle(window);
        Check(surface.Renewals == 1, "canvas loss: a screen that was not off does not renew the canvas");
        SendDisplay(window, 0);
        SendDisplay(window, 1);
        Settle(window);
        Check(Shown(surface) == color && surface is { Backend: "gpu", Renewals: 2 },
            $"canvas loss: the canvas is back when the screen is on again ({surface.RenewalReason})");

        // Many nights in one session: the canvas still works after each. A device that is not let go keeps about a
        // thousand handles and fifteen driver threads until a garbage collection.
        int handles = Handles();
        for (int night = 0; night < 10; night++) { SendDisplay(window, 0); SendDisplay(window, 1); Settle(window); }
        Check(Shown(surface) == color && surface is { Backend: "gpu", Renewals: 12 }, "canvas loss: ten more wakes, the canvas still draws on the GPU");
        int grown = Handles() - handles;
        Check(grown < 1000, $"canvas loss: the lost devices are let go at once ({grown:+0;-0;0} handles after ten wakes)");
        window.Close();
        Settle(window);
    }

    static void Settle(Window window) => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

    static int Handles()
    {
        using var process = System.Diagnostics.Process.GetCurrentProcess();
        return process.HandleCount;
    }

    static object? Field(object owner, string name)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
        {
            const BindingFlags Own = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            if (type.GetField(name, Own) is { } field) return field.GetValue(owner);
            if (type.GetProperty(name, Own) is { } property) return property.GetValue(owner);
        }
        throw new MissingFieldException(owner.GetType().Name, name);
    }

    static void BreakSurface(SkiaSurface surface)
    {
        object renderer = Field(surface.Child, "_renderer")!;
        var device = (nint)Field(Field(renderer, "_context")!, "GLDeviceHandle")!;
        if (!Wgl.DXUnregisterObjectNV(device, (nint)Field(renderer, "DxInteropColorRenderTargetRegisteredHandle")!))
            throw new Exception("The canvas surface could not be taken away");
    }

    // The colour the canvas shows in its middle
    static SKColor Shown(SkiaSurface surface)
    {
        var picture = new RenderTargetBitmap((int)surface.ActualWidth, (int)surface.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(surface);
        var pixel = new byte[4];
        picture.CopyPixels(new Int32Rect(picture.PixelWidth / 2, picture.PixelHeight / 2, 1, 1), pixel, 4, 0);
        return new SKColor(pixel[2], pixel[1], pixel[0], pixel[3]);
    }

    // What Windows sends when the screen goes off (0) and on (1)
    static void SendDisplay(Window window, int state)
    {
        var setting = new DisplaySetting { Id = new("2B84C20E-AD23-4DDF-93DB-05FFBD7EFCA5"), Length = 4, Value = state };
        nint data = Marshal.AllocHGlobal(Marshal.SizeOf<DisplaySetting>());
        try
        {
            Marshal.StructureToPtr(setting, data, false);
            SendPower(new WindowInteropHelper(window).Handle, 0x0218, 0x8013, data);
        }
        finally { Marshal.FreeHGlobal(data); }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct DisplaySetting { public Guid Id; public int Length; public int Value; }

    [DllImport("user32.dll", EntryPoint = "SendMessageW")] private static extern nint SendPower(nint window, int message, nint wide, nint data);
}

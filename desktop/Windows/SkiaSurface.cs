using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;

namespace Extron.Studio.Windows;

// The canvas element: Skia draws into a WriteableBitmap at device pixels, WPF shows it. The same way as
// SkiaSharp.Views.WPF SKElement (software path), which ships no .NET build and brings OpenTK with it.
// Paint receives a canvas already scaled to DIPs, so drawing code works in WPF units.
public sealed class SkiaSurface : FrameworkElement
{
    private WriteableBitmap? bitmap;

    public event Action<SKCanvas>? Paint;

    public SkiaSurface()
    {
        Focusable = true;
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is null || ActualWidth <= 0 || ActualHeight <= 0) return;
        var m = source.CompositionTarget.TransformToDevice;
        int width = (int)Math.Ceiling(ActualWidth * m.M11), height = (int)Math.Ceiling(ActualHeight * m.M22);
        if (bitmap is null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
            bitmap = new WriteableBitmap(width, height, 96 * m.M11, 96 * m.M22, PixelFormats.Pbgra32, null);
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        bitmap.Lock();
        using (var surface = SKSurface.Create(info, bitmap.BackBuffer, bitmap.BackBufferStride))
        {
            surface.Canvas.Scale((float)m.M11, (float)m.M22);
            Paint?.Invoke(surface.Canvas);
            surface.Canvas.Flush();
        }
        bitmap.AddDirtyRect(new Int32Rect(0, 0, width, height));
        bitmap.Unlock();
        drawingContext.DrawImage(bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }
}

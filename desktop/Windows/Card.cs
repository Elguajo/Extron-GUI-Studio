using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Extron.Studio.Windows;

// A floating panel over the canvas with PopkaStudio's shadow (studio.css .card: 0 14px 40px rgba(0,0,0,.45)).
// A DropShadowEffect on the panel is run again on every frame the canvas under it changes: panning ran at 30 fps
// instead of 60 (Radeon 780M, 135 %), 48–55 fps with the shadows off. Here the same effect renders the panel's
// chrome (shadow, background, line) once per size into a bitmap, and every frame only draws that image, as browsers
// cache a box-shadow. The content stays live above it.
public sealed class Card : Border
{
    public const double ShadowBlur = 40, ShadowDepth = 14, ShadowOpacity = 0.45;
    private const double Pad = ShadowBlur + ShadowDepth;

    private ImageSource? chrome;
    private object? madeFor;

    protected override void OnRender(DrawingContext drawingContext)
    {
        var size = RenderSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        double scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var key = (size, scale, Background, BorderBrush, BorderThickness, CornerRadius);
        if (chrome is null || !key.Equals(madeFor))
        {
            chrome = RenderChrome(size, scale);
            madeFor = key;
        }
        drawingContext.DrawImage(chrome, new Rect(-Pad, -Pad, size.Width + 2 * Pad, size.Height + 2 * Pad));
    }

    // The shadow reaches past the panel, but only the panel takes the mouse: the canvas around it stays clickable.
    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) =>
        new Rect(RenderSize).Contains(hitTestParameters.HitPoint) ? new PointHitTestResult(this, hitTestParameters.HitPoint) : null;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        InvalidateVisual();
    }

    private ImageSource RenderChrome(Size size, double scale)
    {
        var shape = new Border
        {
            Width = size.Width,
            Height = size.Height,
            Margin = new Thickness(Pad),
            Background = Background,
            BorderBrush = BorderBrush,
            BorderThickness = BorderThickness,
            CornerRadius = CornerRadius,
            Effect = new DropShadowEffect { BlurRadius = ShadowBlur, ShadowDepth = ShadowDepth, Direction = 270, Opacity = ShadowOpacity, Color = Colors.Black }
        };
        var host = new Grid();
        host.Children.Add(shape);
        var full = new Size(size.Width + 2 * Pad, size.Height + 2 * Pad);
        host.Measure(full);
        host.Arrange(new Rect(full));
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(full.Width * scale), (int)Math.Ceiling(full.Height * scale),
            96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(host);
        bitmap.Freeze();
        return bitmap;
    }
}

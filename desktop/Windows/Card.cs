using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Extron.Studio.Windows;

// A floating panel over the canvas with PopkaStudio's shadow (studio.css .card: 0 14px 40px rgba(0,0,0,.45)).
// A DropShadowEffect on the panel is run again on every frame the canvas under it changes: panning ran at 30 fps
// instead of 60 (Radeon 780M, 135 %), 48–55 fps with the shadows off. Here the same effect renders the panel's
// chrome (shadow, background, line) into a bitmap. Its corners and edges are reused when the card changes size;
// only the flat middle of each edge is stretched. The content stays live above it.
public sealed class Card : Border
{
    public const double ShadowBlur = 40, ShadowDepth = 14, ShadowOpacity = 0.45;
    private const double Pad = ShadowBlur + ShadowDepth;  // the light theme's shadows are smaller and fit in it

    // The light theme has the site's two soft shadows, one inside the other
    private static readonly DropShadowEffect[] Dark = [Shadow(ShadowBlur, ShadowDepth, ShadowOpacity)], Light = [Shadow(2, 1, 0.04), Shadow(16, 4, 0.06)];

    private static DropShadowEffect Shadow(double blur, double depth, double opacity)
    {
        var shadow = new DropShadowEffect { BlurRadius = blur, ShadowDepth = depth, Direction = 270, Opacity = opacity, Color = Colors.Black };
        shadow.Freeze();
        return shadow;
    }

    // Docked at the window's edge: a plain surface, no shadow
    public static readonly DependencyProperty FlatProperty = DependencyProperty.Register(nameof(Flat), typeof(bool), typeof(Card),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
    public bool Flat { get => (bool)GetValue(FlatProperty); set => SetValue(FlatProperty, value); }

    private readonly List<(object Key, Chrome Chrome)> cache = [];
    private const int CachedSizes = 4;

    private sealed record Chrome(BitmapSource[,] Tiles, double EdgeX, double EdgeY);

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (Flat)
        {
            // Border fills only what is inside its line: the canvas under a docked panel showed through a translucent line
            // and, at a fractional scale, between the line and the fill (05-053)
            drawingContext.DrawRectangle(Background, null, new Rect(RenderSize));
            base.OnRender(drawingContext);
            return;
        }
        var size = RenderSize;
        if (size.Width <= 0 || size.Height <= 0) return;
        double scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        // Leave an entire blur radius between the rounded corners and the stretchable centre, so the edge
        // is already constant there. Short cards (the toolbar, for example) keep their exact height.
        double radius = Math.Max(Math.Max(CornerRadius.TopLeft, CornerRadius.TopRight),
            Math.Max(CornerRadius.BottomLeft, CornerRadius.BottomRight));
        double line = Math.Max(Math.Max(BorderThickness.Left, BorderThickness.Right),
            Math.Max(BorderThickness.Top, BorderThickness.Bottom));
        int edge = (int)Math.Ceiling((Pad + ShadowBlur + ShadowDepth + radius + line) * scale);
        double sampleSize = (2 * edge + 1) / scale - 2 * Pad;
        bool flat = (Background is null or SolidColorBrush) && (BorderBrush is null or SolidColorBrush);
        var sample = flat ? new Size(Math.Min(size.Width, sampleSize), Math.Min(size.Height, sampleSize)) : size;
        bool stretchX = size.Width > sample.Width, stretchY = size.Height > sample.Height;
        var key = (sample, stretchX, stretchY, scale, Theme.IsLight, Background, BorderBrush, BorderThickness, CornerRadius);
        int existing = cache.FindIndex(entry => key.Equals(entry.Key));
        Chrome chrome;
        if (existing >= 0)
        {
            chrome = cache[existing].Chrome;
            cache.RemoveAt(existing);
        }
        else chrome = Slice(RenderChrome(sample, scale), stretchX ? edge : 0, stretchY ? edge : 0, scale);
        cache.Add((key, chrome));
        if (cache.Count > CachedSizes) cache.RemoveAt(0);
        var x = Stops(size.Width, chrome.EdgeX);
        var y = Stops(size.Height, chrome.EdgeY);
        // Adjacent image tiles must share device-pixel boundaries, even when layout gives the card a fractional DIP size.
        var guidelines = new GuidelineSet(x.Length == 4 ? [x[1], x[2]] : [], y.Length == 4 ? [y[1], y[2]] : []);
        drawingContext.PushGuidelineSet(guidelines);
        for (int row = 0; row < y.Length - 1; row++)
            for (int col = 0; col < x.Length - 1; col++)
                drawingContext.DrawImage(chrome.Tiles[row, col], new Rect(x[col], y[row], x[col + 1] - x[col], y[row + 1] - y[row]));
        drawingContext.Pop();
    }

    private static double[] Stops(double size, double edge) => edge == 0
        ? [-Pad, size + Pad] : [-Pad, edge - Pad, size + Pad - edge, size + Pad];

    private static Chrome Slice(BitmapSource image, int edgeX, int edgeY, double scale)
    {
        int[] x = edgeX == 0 ? [0, image.PixelWidth] : [0, edgeX, image.PixelWidth - edgeX, image.PixelWidth];
        int[] y = edgeY == 0 ? [0, image.PixelHeight] : [0, edgeY, image.PixelHeight - edgeY, image.PixelHeight];
        var tiles = new BitmapSource[y.Length - 1, x.Length - 1];
        for (int row = 0; row < y.Length - 1; row++)
            for (int col = 0; col < x.Length - 1; col++)
            {
                var tile = new CroppedBitmap(image, new Int32Rect(x[col], y[row], x[col + 1] - x[col], y[row + 1] - y[row]));
                tile.Freeze();
                tiles[row, col] = tile;
            }
        return new(tiles, edgeX / scale, edgeY / scale);
    }

    // The shadow reaches past the panel, but only the panel takes the mouse: the canvas around it stays clickable.
    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters) =>
        new Rect(RenderSize).Contains(hitTestParameters.HitPoint) ? new PointHitTestResult(this, hitTestParameters.HitPoint) : null;

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        cache.Clear();
        InvalidateVisual();
    }

    private BitmapSource RenderChrome(Size size, double scale)
    {
        FrameworkElement shape = new Border
        {
            Width = size.Width,
            Height = size.Height,
            Background = Background,
            BorderBrush = BorderBrush,
            BorderThickness = BorderThickness,
            CornerRadius = CornerRadius
        };
        foreach (var shadow in Theme.IsLight ? Light : Dark) shape = new Border { Child = shape, Effect = shadow };
        shape.Margin = new Thickness(Pad);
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

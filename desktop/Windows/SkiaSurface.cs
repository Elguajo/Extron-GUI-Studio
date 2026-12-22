using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using OpenTK.Graphics.OpenGL;
using OpenTK.Wpf;

namespace Extron.Studio.Windows;

// The canvas element. Skia draws on the GPU (OpenGL into a Direct3D surface that WPF shows as a D3DImage, so the
// floating panels over the canvas stay as they are); where the driver cannot share OpenGL with
// Direct3D — Remote Desktop, a virtual machine, a software-only WPF — it draws on the CPU into a WriteableBitmap.
// Paint receives a canvas already scaled to DIPs, so drawing code works in WPF units. Invalidate asks for a frame.
// EXTRON_STUDIO_CANVAS=cpu forces the CPU path.
public sealed class SkiaSurface : Decorator
{
    private FrameworkElement view = null!;

    public event Action<SKCanvas>? Paint;

    // "gpu" or "cpu", and why the CPU path was taken (for the status bar of a bug report and for tests)
    public string Backend { get; private set; } = "cpu";
    public string? FallbackReason { get; private set; }

    public SkiaSurface()
    {
        Focusable = true;
        string? forced = Environment.GetEnvironmentVariable("EXTRON_STUDIO_CANVAS");
        if (string.Equals(forced, "cpu", StringComparison.OrdinalIgnoreCase)) UseCpu("EXTRON_STUDIO_CANVAS=cpu");
        else if (RenderCapability.Tier >> 16 == 0) UseCpu("WPF renders in software");
        else
        {
            try
            {
                var gpu = new GpuView(this);
                Backend = "gpu";
                Show(gpu);
            }
            catch (Exception ex)
            {
                UseCpu(ex.Message);
            }
        }
    }

    public void Invalidate() => view.InvalidateVisual();

    // On a monitor with another scale WPF asks for a frame only when the size in its units changes too. Otherwise
    // the old picture would stay, stretched, until the next edit or mouse move.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        Invalidate();
    }

    private void Show(FrameworkElement element)
    {
        view = element;
        Child = element;
    }

    // The GPU could not be used: the CPU path takes over for the rest of the session, without losing a frame.
    private void UseCpu(string reason)
    {
        if (view is GpuView old)
        {
            Child = null;
            try { old.Dispose(); } catch (Exception) { /* a broken GL device: nothing more to release */ }
        }
        Backend = "cpu";
        FallbackReason = reason;
        Show(new CpuView(this));
    }

    private void Draw(SKCanvas canvas, double scaleX, double scaleY)
    {
        int saved = canvas.Save();
        try
        {
            canvas.Scale((float)scaleX, (float)scaleY);
            Paint?.Invoke(canvas);
        }
        finally
        {
            canvas.RestoreToCount(saved);  // the next frame starts from a clean matrix and clip
        }
    }

    // OpenTK GLWpfControl gives an OpenGL framebuffer shared with a Direct3D 9Ex surface (WGL_NV_DX_interop) and shows
    // it as a D3DImage. Skia draws into that framebuffer at its own size: SkiaSharp's SKGLElement sizes its target
    // from ActualWidth instead and drew the frame a pixel off and slightly scaled.
    private sealed class GpuView : GLWpfControl
    {
        private const uint Rgba8 = 0x8058;  // GL_RGBA8
        private readonly SkiaSurface owner;
        private GRGlInterface? gl;
        private GRContext? context;
        private GRBackendRenderTarget? target;
        private SKSurface? surface;
        private int framebuffer = -1;

        public GpuView(SkiaSurface owner)
        {
            this.owner = owner;
            Render += Paint;
            Unloaded += (_, _) => ReleaseTarget();
            // Throws PlatformNotSupportedException where the driver has no NV_DX_interop: the CPU path takes over
            Start(new GLWpfControlSettings { MajorVersion = 2, MinorVersion = 1, RenderContinuously = false });
        }

        private void Paint(TimeSpan _)
        {
            int width = FrameBufferWidth, height = FrameBufferHeight;
            var source = PresentationSource.FromVisual(this);
            if (width <= 0 || height <= 0 || source?.CompositionTarget is null) return;
            if (context is null)
            {
                gl = GRGlInterface.Create() ?? throw new InvalidOperationException("Skia found no OpenGL interface.");
                context = GRContext.CreateGl(gl) ?? throw new InvalidOperationException("Skia could not use OpenGL.");
            }
            context.ResetContext();  // GLWpfControl has changed the GL state since the last frame
            GL.GetInteger(GetPName.FramebufferBinding, out int bound);
            if (surface is null || target is null || target.Width != width || target.Height != height || bound != framebuffer)
            {
                ReleaseTarget();
                GL.GetInteger(GetPName.StencilBits, out int stencil);
                GL.GetInteger(GetPName.Samples, out int samples);
                samples = Math.Min(samples, context.GetMaxSurfaceSampleCount(SKColorType.Rgba8888));
                target = new GRBackendRenderTarget(width, height, samples, stencil, new GRGlFramebufferInfo((uint)bound, Rgba8));
                surface = SKSurface.Create(context, target, GRSurfaceOrigin.BottomLeft, SKColorType.Rgba8888)
                    ?? throw new InvalidOperationException("Skia could not draw into the OpenGL framebuffer.");
                framebuffer = bound;
            }
            var m = source.CompositionTarget.TransformToDevice;
            owner.Draw(surface.Canvas, m.M11, m.M22);
            context.Flush();
        }

        private void ReleaseTarget()
        {
            surface?.Dispose();
            surface = null;
            target?.Dispose();
            target = null;
            framebuffer = -1;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            try
            {
                base.OnRender(drawingContext);
            }
            catch (Exception ex)
            {
                // A driver without WGL_NV_DX_interop fails on the first frame; switch after this render pass
                Dispatcher.BeginInvoke(() => { if (owner.view == this) owner.UseCpu(ex.Message); });
            }
        }
    }

    // Skia draws into a WriteableBitmap at device pixels, WPF shows it: SkiaSharp.Views.WPF SKElement's way.
    private sealed class CpuView : FrameworkElement
    {
        private readonly SkiaSurface owner;
        private WriteableBitmap? bitmap;
        private SKSurface? surface;

        public CpuView(SkiaSurface owner) => this.owner = owner;

        protected override void OnRender(DrawingContext drawingContext)
        {
            base.OnRender(drawingContext);
            var source = PresentationSource.FromVisual(this);
            if (source?.CompositionTarget is null || ActualWidth <= 0 || ActualHeight <= 0) return;
            var m = source.CompositionTarget.TransformToDevice;
            int width = (int)Math.Ceiling(ActualWidth * m.M11), height = (int)Math.Ceiling(ActualHeight * m.M22);
            if (bitmap is null || surface is null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
            {
                // The back buffer stays where it is for the bitmap's life, so one Skia surface over it serves every frame
                surface?.Dispose();
                bitmap = new WriteableBitmap(width, height, 96 * m.M11, 96 * m.M22, PixelFormats.Pbgra32, null);
                var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
                surface = SKSurface.Create(info, bitmap.BackBuffer, bitmap.BackBufferStride);
            }
            bitmap.Lock();
            try
            {
                owner.Draw(surface.Canvas, m.M11, m.M22);
                surface.Canvas.Flush();
            }
            finally
            {
                bitmap.AddDirtyRect(new Int32Rect(0, 0, width, height));
                bitmap.Unlock();
            }
            drawingContext.DrawImage(bitmap, new Rect(0, 0, ActualWidth, ActualHeight));
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
        {
            base.OnRenderSizeChanged(sizeInfo);
            InvalidateVisual();
        }
    }
}

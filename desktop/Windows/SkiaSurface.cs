using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SkiaSharp;
using Extron.Studio.Canvas;
using OpenTK.Graphics.OpenGL;
using OpenTK.Wpf;

namespace Extron.Studio.Windows;

// The canvas element. Skia draws on the GPU (OpenGL into a Direct3D surface that WPF shows as a D3DImage, so the
// floating panels over the canvas stay as they are); where the driver cannot share OpenGL with
// Direct3D — Remote Desktop, a virtual machine, a software-only WPF — it draws on the CPU into a WriteableBitmap.
// Paint receives a canvas already scaled to DIPs, so drawing code works in WPF units. Invalidate asks for a frame.
// EXTRON_STUDIO_CANVAS=cpu forces the CPU path.
// Sleep or a driver reset takes the GPU's surfaces away without an error, and the canvas would stay black. Each frame
// checks for that, and a new GPU view takes over; so it does when the screen comes on again.
public sealed class SkiaSurface : Decorator
{
    private FrameworkElement view = null!;
    private DisplayWake? wake;
    private bool gpuWorked;  // a frame was drawn on the GPU: worth trying again after a loss

    public event Action<SKCanvas>? Paint;

    // "gpu" or "cpu", and why the CPU path was taken (for the status bar of a bug report and for tests)
    public string Backend { get; private set; } = "cpu";
    public string? FallbackReason { get; private set; }
    // How many times the GPU view was made again, and why the last time
    public int Renewals { get; private set; }
    public string? RenewalReason { get; private set; }

    public SkiaSurface()
    {
        Focusable = true;
        Loaded += (_, _) =>
        {
            wake?.Dispose();
            wake = PresentationSource.FromVisual(this) is HwndSource source
                ? new DisplayWake(source, () => { if (gpuWorked) Renew("the screen is on again"); }, Invalidate) : null;
        };
        Unloaded += (_, _) => { wake?.Dispose(); wake = null; };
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

    // The GPU could not be used: the CPU path takes over, without losing a frame, until the screen comes on again.
    private void UseCpu(string reason)
    {
        ReleaseGpu();
        Backend = "cpu";
        FallbackReason = reason;
        Show(new CpuView(this));
    }

    // A new device, context and surface in place of the lost ones; the document and the camera are not touched
    private void Renew(string reason)
    {
        ReleaseGpu();
        try
        {
            var gpu = new GpuView(this);
            Backend = "gpu";
            FallbackReason = null;
            Renewals++;
            RenewalReason = reason;
            Show(gpu);
        }
        catch (Exception ex)
        {
            UseCpu(ex.Message);
        }
    }

    private void ReleaseGpu()
    {
        if (view is not GpuView old) return;
        Child = null;
        old.Release();
    }

    // A view that never drew a frame would only be lost again
    private void Lost(GpuView lost, string reason)
    {
        if (view != lost) return;
        if (lost.Drew) Renew(reason); else UseCpu(reason);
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
        private string? lost;
        private readonly Func<int>? deviceState;

        public bool Drew { get; private set; }

        public GpuView(SkiaSurface owner)
        {
            this.owner = owner;
            Render += Paint;
            Unloaded += (_, _) => ReleaseTarget();
            // Throws PlatformNotSupportedException where the driver has no NV_DX_interop: the CPU path takes over
            Start(new GLWpfControlSettings { MajorVersion = 2, MinorVersion = 1, RenderContinuously = false });
            deviceState = DeviceState();
        }

        // IDirect3DDevice9Ex::CheckDeviceState of the control's own device, which it does not expose
        private Func<int>? DeviceState()
        {
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            object? renderer = typeof(GLWpfControl).GetField("_renderer", Any)?.GetValue(this);
            object? dx = renderer?.GetType().GetField("_context", Any)?.GetValue(renderer);
            object? device = dx?.GetType().GetProperty("DxDevice", Any)?.GetValue(dx);
            if (device?.GetType().GetProperty("Handle", Any)?.GetValue(device) is not nint handle || handle == 0) return null;
            nint method = Marshal.ReadIntPtr(Marshal.ReadIntPtr(handle), 128 * nint.Size);
            var check = Marshal.GetDelegateForFunctionPointer<CheckDeviceState>(method);
            return () => check(handle, 0);
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int CheckDeviceState(nint device, nint window);

        private void Paint(TimeSpan _)
        {
            int width = FrameBufferWidth, height = FrameBufferHeight;
            var source = PresentationSource.FromVisual(this);
            if (width <= 0 || height <= 0 || source?.CompositionTarget is null) return;
            // The control locks the shared surface before this and ignores a failure: the framebuffer tells
            var status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            if (status != FramebufferErrorCode.FramebufferComplete)
            {
                lost = $"OpenGL lost the shared surface ({status})";
                return;
            }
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
            // Below zero: lost, hung or removed. A covered window or a new display mode is not an error.
            if (deviceState?.Invoke() is int state and < 0) lost = $"Direct3D lost the device (0x{state:X8})";
            else Drew = owner.gpuWorked = true;
        }

        // The GL context goes away with everything Skia made in it, so Skia only has to forget its objects
        public void Release()
        {
            try
            {
                // WPF's image holds the surface, and with it the whole Direct3D device, until a garbage collection
                foreach (var image in VisualTreeHelper.GetDrawing(this) is { } drawn ? Images(drawn) : [])
                {
                    image.Lock();
                    image.SetBackBuffer(D3DResourceType.IDirect3DSurface9, 0);
                    image.Unlock();
                }
                ReleaseTarget();
                context?.AbandonContext();
                context?.Dispose();
                context = null;
                gl?.Dispose();
                gl = null;
                Dispose();
            }
            catch (Exception) { /* a broken device: nothing more to release */ }
        }

        private static IEnumerable<D3DImage> Images(DrawingGroup group) => group.Children.SelectMany(drawing => drawing switch
        {
            DrawingGroup inner => Images(inner),
            ImageDrawing { ImageSource: D3DImage image } => [image],
            _ => [],
        });

        private void ReleaseTarget()
        {
            if (surface is not null) CanvasRenderer.Forget(surface);
            surface?.Dispose();
            surface = null;
            target?.Dispose();
            target = null;
            framebuffer = -1;
        }

        protected override void OnRender(DrawingContext drawingContext)
        {
            if (lost is not null) return;  // the replacement is on its way
            try
            {
                base.OnRender(drawingContext);
            }
            catch (Exception ex)
            {
                // A driver without WGL_NV_DX_interop fails on the first frame, a lost device on a new size
                lost = ex.Message;
            }
            if (lost is { } reason) Dispatcher.BeginInvoke(() => owner.Lost(this, reason));  // after this render pass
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
                if (surface is not null) CanvasRenderer.Forget(surface);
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

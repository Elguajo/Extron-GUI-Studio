using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Canvas;

namespace Editor.Windows;

// The zoom (05-119): the wheel under the mouse, the buttons and keys about the middle of the field. The scale glides to its
// goal frame by frame (ZoomGlide), the point it was asked at stays in place all the way.
public partial class EditorWindow
{
    private readonly ZoomGlide zoom = new();
    private TimeSpan? lastZoomFrame;

    // For the tests, which wait until it stands
    public bool Zooming => zoom.Moving;

    // A touchpad and a fine wheel send parts of a turn, many a second: those are smooth as they come
    private void SurfaceWheel(object sender, MouseWheelEventArgs e) => Wheel(e.Delta, e.GetPosition(Surface));

    // Public for the tests, which cannot place the mouse
    public void Wheel(int delta, Point at) => ZoomAt(Math.Exp(delta / 120.0 * 0.15), at, glide: zoom.Moving || delta % 120 == 0);

    private void ZoomIn(object sender, RoutedEventArgs e) => ZoomAt(1.25, Middle);
    private void ZoomOut(object sender, RoutedEventArgs e) => ZoomAt(0.8, Middle);

    // Turns that follow one another add up: each is counted from where the zoom is going
    private void ZoomAt(double factor, Point at, bool glide = true) => ZoomTo(zoom.Goal(camera) * factor, at, glide);

    private void ZoomTo(double scale, Point at, bool glide = true)
    {
        fitted = false;
        bool moving = zoom.Moving;
        zoom.Aim(scale, at.X, at.Y);
        // A gesture under way measures by the scale, and Windows may be told to animate nothing
        if (!glide || tool is not null || !SystemParameters.ClientAreaAnimation) { FinishZoom(); return; }
        if (!moving) CompositionTarget.Rendering += ZoomFrame;
    }

    private void ZoomFrame(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (lastZoomFrame == now) return;
        // A frame that came late does not throw the field forward
        double elapsed = lastZoomFrame is { } last ? Math.Min(50, (now - last).TotalMilliseconds) : 12;
        lastZoomFrame = now;
        ShowZoomed(zoom.Step(camera, elapsed));
        if (!zoom.Moving) StopZoom();
    }

    private void ShowZoomed(Camera next)
    {
        // The end of a drag of the field under way moves with it
        if (panTarget is { } target)
        {
            var (x, y) = zoom.Carry(target.X, target.Y, next.Scale / camera.Scale);
            panTarget = new Point(x, y);
        }
        camera = next;
        ShowZoom();
        Surface.Invalidate();
    }

    // At its goal at once
    private void FinishZoom()
    {
        if (zoom.Moving) ShowZoomed(zoom.End(camera));
        StopZoom();
    }

    // Where it stands
    private void StopZoom()
    {
        CompositionTarget.Rendering -= ZoomFrame;
        zoom.Stop();
        lastZoomFrame = null;
    }

    // The camera is put elsewhere: nothing carries it further
    private void StopCamera()
    {
        StopPanFrames();
        StopZoom();
    }
}

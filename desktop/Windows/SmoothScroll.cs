using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Editor.Canvas;

namespace Editor.Windows;

// The wheel over every list, panel and window of the editor (05-128). WPF jumps three lines at once for a notch, and as far
// for each of the small parts a touchpad sends. Here a notch glides, and a part of it goes as far as it says.
public static class SmoothScroll
{
    private const double Line = 16;  // of WPF's own scrolling
    private static readonly ConditionalWeakTable<ScrollViewer, Glide> glides = [];
    private static bool on;

    // For the whole program, once: a new list needs nothing of its own
    public static void Enable()
    {
        if (on) return;
        on = true;
        EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.MouseWheelEvent, new MouseWheelEventHandler(Turned));
    }

    // For the tests, which wait until it stands
    public static bool Moves(ScrollViewer scroll) => glides.TryGetValue(scroll, out var glide) && glide.Moving;

    private static void Turned(object sender, MouseWheelEventArgs e)
    {
        // A text field scrolls itself
        if (sender is not ScrollViewer { ScrollableHeight: > 0 } scroll || scroll.TemplatedParent is TextBoxBase) return;
        e.Handled = true;
        // As many lines as Windows is told to, or a page
        double notch = SystemParameters.WheelScrollLines is >= 0 and var lines ? lines * Line : scroll.ViewportHeight;
        glides.GetValue(scroll, own => new(own)).Turn(-e.Delta / 120.0 * notch, soft: e.Delta % 120 == 0 && SystemParameters.ClientAreaAnimation);
    }

    private sealed class Glide(ScrollViewer scroll)
    {
        private readonly ScrollGlide way = new();
        private double put, extent;
        private TimeSpan? last;

        public bool Moving => last is not null;

        public void Turn(double by, bool soft)
        {
            bool moving = Moving;
            // Still where it was put: the parts of a pixel left over then count too, or slow fingers would move nothing
            way.Turn(Math.Abs(scroll.VerticalOffset - put) < 1 ? way.At : scroll.VerticalOffset, by, scroll.ScrollableHeight, soft);
            if (moving || !way.Moving) return;
            (put, extent, last) = (scroll.VerticalOffset, scroll.ExtentHeight, TimeSpan.Zero);
            CompositionTarget.Rendering += Frame;
        }

        private void Frame(object? sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (last == now) return;
            double off = scroll.VerticalOffset - put;
            if (scroll.ExtentHeight != extent) way.Shift(off);
            // The scroll bar, a key or the program itself has put it elsewhere
            else if (Math.Abs(off) > 1) way.Stop();
            if (!scroll.IsVisible) way.Stop();
            if (!way.Moving) { Stop(); return; }
            extent = scroll.ExtentHeight;
            // A frame that came late does not throw the content forward
            double elapsed = last == TimeSpan.Zero ? 12 : Math.Min(50, (now - last!.Value).TotalMilliseconds);
            last = now;
            // On the monitor's own pixels, or the text swims
            double pixel = VisualTreeHelper.GetDpi(scroll).DpiScaleY;
            put = Math.Clamp(Math.Round(way.Step(elapsed, scroll.ScrollableHeight) * pixel) / pixel, 0, scroll.ScrollableHeight);
            scroll.ScrollToVerticalOffset(put);
            if (!way.Moving) Stop();
        }

        private void Stop()
        {
            CompositionTarget.Rendering -= Frame;
            last = null;
        }
    }
}

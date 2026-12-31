using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Model;
using Editor.Windows;

// 05-128: the wheel over lists and panels
internal static partial class Program
{
    static void CheckScroll(string dir)
    {
        // The way itself, without a window
        List<double> Way(ScrollGlide glide, double most, double frame)
        {
            var way = new List<double>();
            while (glide.Moving && way.Count < 1000) way.Add(glide.Step(frame, most));
            return way;
        }
        ScrollGlide From(double from, double by, double most, bool soft = true) { var glide = new ScrollGlide(); glide.Turn(from, by, most, soft); return glide; }
        var notch = Way(From(100, 48, 1000), 1000, 16);
        Check(notch[^1] == 148 && notch[0] is > 100 and < 124 && notch.Zip(notch.Skip(1)).All(pair => pair.First < pair.Second) && notch.Count is > 6 and < 30, "scroll: a notch glides to its place and does not swing past it");
        Check(Math.Abs(From(0, 48, 1000).Step(64, 1000) - Way(From(0, 48, 1000), 1000, 16)[3]) < 1e-9, "scroll: the way goes by the time, not by the frames");
        var two = From(0, 48, 1000);
        two.Step(16, 1000);
        two.Turn(two.At, 48, 1000);
        Check(Way(two, 1000, 16)[^1] == 96, "scroll: notches that follow one another add up");
        two.Turn(two.At, -200, 1000);
        Check(Way(two, 1000, 16)[^1] == 0 && !From(1000, 48, 1000).Moving && Way(From(990, 48, 1000), 1000, 16)[^1] == 1000, "scroll: it stops at both ends");
        Check(Way(From(0, 4.8, 1000, soft: false), 1000, 16) is [4.8], "scroll: a part of a notch is there with the next frame");
        var shorter = From(0, 480, 1000);
        shorter.Step(16, 1000);
        Check(Way(shorter, 200, 16)[^1] == 200, "scroll: a list that got shorter under way");

        // The window
        string file = System.IO.Path.Combine(dir, "Scroll.jilo");
        ProjectFile.Create(file, LargeProject(3, 1000)).Dispose();
        var window = new EditorWindow(file) { Width = 1200, Height = 800, ShowActivated = false, ShowInTaskbar = false };
        try
        {
            window.Show();
            Settle(window);
            var list = (ItemsControl)window.FindName("LayerRows");
            var scroll = (ScrollViewer)list.Template.FindName("LayerScroll", list);
            double lines = SystemParameters.WheelScrollLines, step = lines < 0 ? scroll.ViewportHeight : 16 * lines;
            void Turn(UIElement at, int delta) => at.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.MouseWheelEvent });
            void Wait(ScrollViewer of)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                do Settle(window); while (SmoothScroll.Moves(of) && clock.ElapsedMilliseconds < 5000);
                Check(!SmoothScroll.Moves(of), "scroll: it comes to a stand");
            }
            bool At(ScrollViewer of, double offset) => Math.Abs(of.VerticalOffset - offset) <= 1;

            Turn(scroll, -120);
            Check(scroll.VerticalOffset == 0 && SmoothScroll.Moves(scroll), "layers: a notch does not jump");
            Wait(scroll);
            Check(At(scroll, step), $"layers: a notch goes as far as Windows says ({scroll.VerticalOffset:0.0} of {step})");
            Turn(scroll, -120);
            Turn(scroll, -120);
            Wait(scroll);
            Check(At(scroll, 3 * step), "layers: two notches at once are two");
            for (int i = 0; i < 40; i++) { Turn(scroll, 3); Settle(window); }
            Wait(scroll);
            Check(At(scroll, 2 * step), $"layers: forty small parts of a touchpad are one notch, not forty ({scroll.VerticalOffset:0.0})");

            // Another hand on it
            Turn(scroll, -120);
            scroll.ScrollToVerticalOffset(5000);
            Wait(scroll);
            Check(Math.Abs(scroll.VerticalOffset - 5000) <= step + 1, "layers: put elsewhere under way, it is not pulled back");
            scroll.ScrollToTop();
            Wait(scroll);
            Turn(scroll, 120);
            Wait(scroll);
            Check(scroll.VerticalOffset == 0, "layers: nothing above the first row");

            // The panel on the right builds all its rows, the list above only those in view
            window.Session.Select(window.Session.Screens[0].Layers[^1].Key);
            window.InspectorPanel.MaxHeight = 200;
            Settle(window);
            var side = Below<ScrollViewer>(window.InspectorPanel).First(found => found.TemplatedParent is null);
            Check(side.ScrollableHeight > 0, "properties: there is something to scroll");
            Turn(side, -120);
            Check(side.VerticalOffset == 0 && SmoothScroll.Moves(side), "properties: a notch does not jump");
            Wait(side);
            Check(At(side, Math.Min(step, side.ScrollableHeight)), "properties: a notch");
        }
        finally { window.Close(); }
    }
}

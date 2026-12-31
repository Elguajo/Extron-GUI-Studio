using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Editor.Core.Model;
using Editor.Windows;

// How lists and panels scroll under the wheel (05-128): twenty notches, one every 50 ms, the first ones over rows not built
// yet. A leap is what one frame moves the rows by, the frames are the time from one to the next.
internal static partial class Program
{
    static void MeasureScroll(DirectoryInfo folder)
    {
        string dir = folder.FullName;
        string file = Path.Combine(dir, "Layers.jilo"), pages = Path.Combine(dir, "Screens.jilo");
        ProjectFile.Create(file, LargeProject(3, 1000)).Dispose();
        ProjectFile.Create(pages, LargeProject(60, 50)).Dispose();
        var window = new EditorWindow(file) { Width = 1200, Height = 560, ShowActivated = false, ShowInTaskbar = false };
        window.Show();
        void Settle() { window.UpdateLayout(); window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); }
        static IEnumerable<ScrollViewer> Inside(DependencyObject at) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at))
            .Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(child => child is ScrollViewer { ScrollableHeight: > 0, ComputedVerticalScrollBarVisibility: Visibility.Visible } own ? [own] : Inside(child));

        void Roll(string name, DependencyObject at, int delta = -120, int every = 50, int count = 20)
        {
            Settle();
            if (Inside(at).FirstOrDefault() is not { } scroll) { Console.WriteLine($"| {name} | nothing to scroll |"); return; }
            scroll.ScrollToTop();
            Settle();
            var target = (UIElement)VisualTreeHelper.GetChild(scroll, 0);
            var frames = new List<(double Time, double Offset)>();
            // By the row itself: a list that meets the true heights of its rows counts its offset anew, and nothing leaps
            (FrameworkElement Element, object? Row, double Y)? seen = null;
            double moved = 0, was = scroll.VerticalOffset;
            int lost = 0;
            void Follow()
            {
                if (seen is { } before && before.Element.IsVisible && before.Element.DataContext == before.Row && scroll.IsAncestorOf(before.Element))
                    moved += before.Y - before.Element.TranslatePoint(new(), scroll).Y;
                else { moved += scroll.VerticalOffset - was; if (scroll.VerticalOffset != was) lost++; }
                was = scroll.VerticalOffset;
                seen = null;
                VisualTreeHelper.HitTest(scroll, null, hit =>
                {
                    if (hit.VisualHit is FrameworkElement { DataContext: var row } element && element.ActualHeight < scroll.ActualHeight) seen = (element, row, element.TranslatePoint(new(), scroll).Y);
                    return seen is null ? HitTestResultBehavior.Continue : HitTestResultBehavior.Stop;
                }, new PointHitTestParameters(new(scroll.ActualWidth / 3, scroll.ActualHeight * (delta < 0 ? .75 : .25))));
            }
            void Frame(object? sender, EventArgs e)
            {
                double time = ((RenderingEventArgs)e).RenderingTime.TotalMilliseconds;
                if (frames.Count > 0 && frames[^1].Time == time) return;
                Follow();
                frames.Add((time, moved));
            }
            CompositionTarget.Rendering += Frame;
            int sent = 0;
            var done = new DispatcherFrame();
            var timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(every) };
            var last = System.Diagnostics.Stopwatch.StartNew();
            timer.Tick += (_, _) =>
            {
                if (sent++ < count) { target.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.MouseWheelEvent }); last.Restart(); }
                else if (last.ElapsedMilliseconds > 500) { timer.Stop(); done.Continue = false; }
            };
            timer.Start();
            Dispatcher.PushFrame(done);
            CompositionTarget.Rendering -= Frame;
            // From the first move to the last one
            int from = frames.FindIndex(frame => frame.Offset != frames[0].Offset), to = frames.FindIndex(frame => frame.Offset == frames[^1].Offset);
            var way = frames[Math.Max(0, from - 1)..(to + 1)];
            var pairs = way.Zip(way.Skip(1)).ToList();
            double At(IEnumerable<double> values, double part) { var sorted = values.Order().ToList(); return sorted[(int)((sorted.Count - 1) * part)]; }
            var steps = pairs.Select(pair => pair.Second.Time - pair.First.Time).ToList();
            var leaps = pairs.Select(pair => Math.Abs(pair.Second.Offset - pair.First.Offset)).ToList();
            Console.WriteLine($"| {name} | {way[^1].Offset - way[0].Offset:0} | {leaps.Max():0} | {100.0 * leaps.Count(leap => leap == 0) / leaps.Count:0} % | {At(steps, .5):0.0} / {At(steps, .95):0.0} / {steps.Max():0.0} |{(lost > 0 ? $" {lost} frames by the bar" : "")}");
        }

        Console.WriteLine("| Scrolled | Way, px | Largest leap, px | Frames that stand still | Frame, ms: median / p95 / most |\n|---|---:|---:|---:|---:|");
        T Part<T>(string name) => (T)window.FindName(name);
        for (int round = 0; round < 2; round++)
        {
            Roll("Layers, 1 000", Part<DependencyObject>("LayersPanel"));
            Roll("Layers, a touchpad", Part<DependencyObject>("LayersPanel"), -12, 10, 60);
            window.Start(pages);
            Roll("Screens, 60", Part<DependencyObject>("ScreensPanel"));
            window.Start(file);
            window.Session.Select(window.Session.Screens[0].Layers[^1].Key);
            window.InspectorPanel.MaxHeight = 200;
            Roll("Properties", window.InspectorPanel);
            window.InspectorPanel.MaxHeight = double.PositiveInfinity;
            window.Session.Select(null);
            window.OpenKeys();
            Roll("Settings, Keys", Part<DependencyObject>("KeysPane"));
            window.ShowSettings(false);
            var keys = window.ShortcutsWindow();
            keys.ShowActivated = false;
            keys.Show();
            Roll("Shortcuts", keys);
            keys.Close();
        }
        window.Close();
    }
}

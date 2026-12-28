using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using Editor.Canvas;
using Editor.Core.Model;
using Editor.Windows;

internal static partial class Program
{
    const int GpuSteps = 100;
    static List<(string Name, string Value)> MeasureGpu(int size, string dir, double soak = 0)
    {
        if (size < 50 || size > 1500 || 3000 % size != 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        string file = Path.Combine(dir, $"Gpu-{size}.jilo");
        ProjectFile.Create(file, LargeProject(3000 / size, size)).Dispose();
        var window = new EditorWindow(file) { Width = 1440, Height = 900, ShowInTaskbar = false };
        var surface = (SkiaSurface)window.FindName("Surface");
        var session = window.Session;
        int frames = 0;
        string? renderer = null;
        bool capture = false;
        byte[]? pixels = null;
        surface.Paint += canvas =>
        {
            frames++;
            if (renderer is null && surface.Backend == "gpu")
                renderer = OpenTK.Graphics.OpenGL.GL.GetString(OpenTK.Graphics.OpenGL.StringName.Renderer);
            if (capture)
            {
                using var image = canvas.Surface?.Snapshot();
                if (image is not null)
                {
                    using var bitmap = SkiaSharp.SKBitmap.FromImage(image);
                    pixels = bitmap.Bytes;
                }
            }
        };
        void Settle() => window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        void Frame(Action action)
        {
            int before = frames;
            action();
            surface.Invalidate();
            var deadline = Stopwatch.StartNew();
            do
            {
                Settle();
                if (surface.Backend != "gpu")
                    throw new InvalidOperationException($"GPU unavailable: {surface.FallbackReason}");
                if (deadline.ElapsedMilliseconds > 3000)
                    throw new TimeoutException("The visible GPU canvas did not draw a frame.");
                if (frames == before) Thread.Sleep(1);
            } while (frames == before);
        }
        var rows = new List<(string, string)>();
        void Time(string name, Action<int> action)
        {
            var times = new List<double>();
            var actions = new List<double>();
            long bytes = 0;
            for (int i = 0; i < Warm + GpuSteps; i++)
            {
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                double actionMs = 0;
                Frame(() =>
                {
                    long begin = Stopwatch.GetTimestamp();
                    action(i);
                    actionMs = Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
                });
                if (i < Warm) continue;
                times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                actions.Add(actionMs);
                bytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
            }
            times.Sort();
            actions.Sort();
            var result = FormattableString.Invariant($"{times[GpuSteps / 2]:F2} / {times[(int)(GpuSteps * .95)]:F2}; {(double)bytes / GpuSteps / 1048576:F2}");
            rows.Add((name, result));
            Console.WriteLine($"{name}: {result}; action median {actions[GpuSteps / 2]:F2} ms");
        }
        // Memory over minutes of work (05-019): each cycle ends where it began, so what grows from one reading to the next is kept by mistake
        void Soak()
        {
            var some = Enumerable.Range(1, 50).Select(i => $"p1-l{i}").ToArray();
            var all = Enumerable.Range(1, size).Select(i => $"p1-l{i}").ToArray();
            var first = session.RectOf("p1-l1");
            var time = Stopwatch.StartNew();
            int cycles = 0, readings = 0;
            using var process = Process.GetCurrentProcess();
            void Read()
            {
                Settle();
                for (int i = 0; i < 2; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
                long heap = GC.GetTotalMemory(true);
                process.Refresh();
                Console.WriteLine(FormattableString.Invariant($"{time.Elapsed.TotalMinutes:F1} min, {cycles} cycles: managed {heap / 1048576.0:F1} MB, private {process.PrivateMemorySize64 / 1048576.0:F0} MB, handles {process.HandleCount}, GC {GC.CollectionCount(0)}/{GC.CollectionCount(1)}/{GC.CollectionCount(2)}"));
            }
            while (time.Elapsed.TotalMinutes < soak)
            {
                for (int i = 1; i <= 5; i++) Frame(() => session.Select($"p1-l{i * 7}"));
                foreach (var keys in new[] { some, all })
                {
                    Frame(() => session.SelectMany(keys));
                    for (int i = 0; i < 5; i++) Frame(() => window.EditKey(Key.Right, ModifierKeys.None));
                }
                Frame(() => session.EditProperty("p1-l2", "name", $"Cycle {cycles}"));
                while (session.CanUndo) Frame(() => session.Undo());
                Frame(() => session.Select("p1-l1"));
                var grab = window.View.ToView(first.X + 5, first.Y + 5);
                Frame(() => window.StartDrag("p1-l1", Grip.None, new Point(grab.X, grab.Y)));
                for (int i = 0; i < 5; i++) Frame(() => window.DragTo(new Point(grab.X + 5 + i, grab.Y + 5), ModifierKeys.None));
                Frame(() => window.EditKey(Key.Escape, ModifierKeys.None));
                Frame(() => window.View = new Camera(cycles % 2 == 0 ? .6 : .5, 40, 40));
                Frame(() => session.ShowScreen("p2"));
                Frame(() => session.ShowScreen("p1"));
                if (session.RectOf("p1-l1") != first) throw new InvalidOperationException("A cycle did not end where it began.");
                cycles++;
                if (time.Elapsed.TotalMinutes >= soak * readings / 10) { Read(); readings++; }
            }
            Read();
            Console.WriteLine($"Frames drawn: {frames}; GPU renewals: {surface.Renewals}");
        }
        try
        {
            window.Show();
            Settle();
            Frame(() => window.View = new Camera(.5, 40, 40));
            var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(surface);
            Console.WriteLine($"GPU: {renderer}; surface {surface.ActualWidth:F0} x {surface.ActualHeight:F0} DIP, DPI {dpi.PixelsPerInchX:F0}; backend {surface.Backend}");
            if (soak > 0) { Soak(); return rows; }
            Time("Select", i => session.Select($"p1-l{i % 40 + 1}"));
            foreach (var (label, count) in new[] { ("1", 1), ("50", 50), ("all", size) })
            {
                var keys = Enumerable.Range(1, count).Select(i => $"p1-l{i}").ToArray();
                Frame(() => session.SelectMany(keys));
                var original = keys.ToDictionary(key => key, session.RectOf);
                Time($"Full step {label}", _ => window.EditKey(Key.Right, ModifierKeys.None));
                if (keys.Any(key => session.RectOf(key) != original[key] with { X = original[key].X + Warm + GpuSteps }))
                    throw new InvalidOperationException("GPU benchmark did not move the selection.");
            }
            Frame(() => session.Select("p1-l1"));
            // Compare the first GPU frame with the same page after its stable-image cache is populated.
            Frame(() => window.View = new Camera(.51, 40, 40));
            capture = true;
            Frame(() => window.View = new Camera(.5, 40, 40));
            var fresh = pixels;
            Frame(() => { });
            Frame(() => { });
            capture = false;
            if (fresh is null || pixels is null || !fresh.SequenceEqual(pixels))
                throw new InvalidOperationException("The cached GPU frame differs from the fresh GPU frame.");
            Console.WriteLine($"GPU frame comparison: {fresh.Length} bytes equal");
            Time("Paint", _ => { });
            var held = session.RectOf("p1-l1");
            var grab = window.View.ToView(held.X + 5, held.Y + 5);
            Frame(() => window.StartDrag("p1-l1", Grip.None, new Point(grab.X, grab.Y)));
            Time("Drag", i => window.DragTo(new Point(grab.X + 5 + i, grab.Y + 5 + i % 7), ModifierKeys.None));
            Frame(() => window.EditKey(Key.Escape, ModifierKeys.None));
            if (session.RectOf("p1-l1") != held) throw new InvalidOperationException("Escape did not cancel the drag.");
            Time("Page switch", i => session.ShowScreen(i % 2 == 0 ? "p2" : "p1"));
            // Pages are rarely equal: the layer list has to take away and add rows
            session.ShowScreen("p3");
            session.SelectMany(Enumerable.Range(1, size * 7 / 10).Select(i => $"p3-l{i}").ToArray());
            Frame(session.DeleteSelection);
            Time("Page switch, 30 % layers", i => session.ShowScreen(i % 2 == 0 ? "p1" : "p3"));
            // Every frame of a zoom has a scale of its own, so nothing drawn before it is of use (05-119)
            session.ShowScreen("p1");
            Time("Zoom", i => window.View = new Camera(.5 * Math.Pow(1.005, i % 100), 40, 40));
            Console.WriteLine($"Frames drawn: {frames}; GPU renewals: {surface.Renewals}");
            window.SaveProject(); // Only the generated temporary project is changed.
            return rows;
        }
        finally { window.Close(); }
    }
}

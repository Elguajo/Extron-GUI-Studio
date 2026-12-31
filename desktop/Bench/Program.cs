using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

// What one action costs in projects of 100, 500, 1000 and 3000 layers, 50 on a page. A window step is the action, the
// WPF layout and the canvas drawn on the CPU, without the GPU and the screen, so a run repeats on one computer.
// Usage: dotnet run --project desktop/Bench -c Release
// -- --scroll: how lists and panels move under the wheel (Scroll.cs)
internal static partial class Program
{
    const int Warm = 5, Steps = 30;

    [STAThread]
    static void Main(string[] args)
    {
        var dir = Directory.CreateTempSubdirectory("EditorBench-");
        Environment.SetEnvironmentVariable("JILO_SETTINGS", Path.Combine(dir.FullName, "settings.json"));
        bool soak = args.FirstOrDefault() == "--soak", scroll = args.FirstOrDefault() == "--scroll", gpu = soak || scroll || args.FirstOrDefault() == "--gpu";
        Environment.SetEnvironmentVariable("JILO_CANVAS", gpu ? null : "cpu");
        _ = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };  // the theme stands on it
        try
        {
            if (scroll) { MeasureScroll(dir); return; }
            if (soak)
            {
                MeasureGpu(1000, dir.FullName, args.Length > 1 ? double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 10);
                return;
            }
            bool dense = gpu || args.FirstOrDefault() == "--dense";
            var sizesArg = dense ? args.Skip(1).ToArray() : args;
            int[] sizes = sizesArg.Length > 0 ? [.. sizesArg.Select(int.Parse)] : dense ? [50, 500, 1000] : [100, 500, 1000, 3000];
            Console.WriteLine($"{Environment.ProcessorCount} threads, .NET {Environment.Version}, {(gpu ? GpuSteps : dense ? DenseSteps : Steps)} steps after {Warm}, median / p95 in ms; MB allocated by a step");
            var results = sizes.Select(size => gpu ? MeasureGpu(size, dir.FullName) : dense ? MeasureDense(size, dir.FullName) : Measure(size, dir.FullName)).ToList();
            Console.WriteLine($"| {(dense ? "Layers per page (3000 total)" : "Layers")} | {string.Join(" | ", sizes)} |");
            Console.WriteLine($"|---|{string.Concat(sizes.Select(_ => "---|"))}");
            for (int row = 0; row < results[0].Count; row++)
                Console.WriteLine($"| {results[0][row].Name} | {string.Join(" | ", results.Select(r => r[row].Value))} |");
        }
        finally { dir.Delete(true); }
    }

    static List<(string Name, string Value)> Measure(int size, string dir)
    {
        var rows = new List<(string, string)>();
        void Time(string name, Action<int> action, int steps = Steps, Action<int>? before = null)
        {
            var times = new List<double>();
            long bytes = 0;
            for (int i = 0; i < Warm + steps; i++)
            {
                if (i == Warm) bytes = GC.GetTotalAllocatedBytes();
                before?.Invoke(i);
                long from = Stopwatch.GetTimestamp();
                action(i);
                if (i >= Warm) times.Add(Stopwatch.GetElapsedTime(from).TotalMilliseconds);
            }
            double each = (GC.GetTotalAllocatedBytes() - bytes) / 1048576.0 / steps;
            times.Sort();
            rows.Add((name, FormattableString.Invariant($"{times[times.Count / 2]:F1} / {times[(int)(times.Count * .95)]:F1}; {each:F1}")));
        }

        string file = Path.Combine(dir, $"Bench-{size}.studio.json");
        ProjectFile.Create(file, LargeProject(size / 50, 50)).Dispose();
        Time("Open the file", _ => ProjectFile.Open(file).Dispose(), 10);

        var window = new EditorWindow(file) { View = new Camera(.5, 40, 40) };
        var session = window.Session;
        var area = new Size(1440, 900);
        window.Measure(area);
        window.Arrange(new Rect(area));
        using var surface = SKSurface.Create(new SKImageInfo(1440, 900));
        void Show()
        {
            window.UpdateLayout();
            window.Paint(surface.Canvas);
            surface.Canvas.Flush();
        }

        Show();
        Time("Select a layer", i => { session.Select($"p1-l{i % 40 + 1}"); Show(); });
        session.Select("p1-l2");
        var held = session.RectOf("p1-l2");
        var grab = window.View.ToView(held.X + 5, held.Y + 5);
        window.StartDrag("p1-l2", Grip.None, new Point(grab.X, grab.Y));
        Time("Drag, one mouse move", i => { window.DragTo(new Point(grab.X + 5 + i, grab.Y + 5 + i % 7), ModifierKeys.None); Show(); });
        window.EditKey(Key.Escape, ModifierKeys.None);
        Time("Arrow key", _ => { window.EditKey(Key.Right, ModifierKeys.None); Show(); });
        session.SelectAll();
        Time("Arrow key, 50 layers", _ => { window.EditKey(Key.Right, ModifierKeys.None); Show(); });
        Time("Duplicate and undo, 50 layers", _ => { session.SelectAll(); session.DuplicateSelection(); session.Undo(); Show(); }, 10);
        session.Select("p1-l2");
        for (int i = 0; i < Warm + Steps; i++) session.SetRect("p1-l2", held with { X = held.X + 1 + i });
        Time("Undo", _ => { session.Undo(); Show(); });
        Time("Redo", _ => { session.Redo(); Show(); });
        Time("Save", i => { session.SetRect("p1-l2", held with { Y = held.Y + 1 + i }); window.SaveProject(); }, 10);
        Task writing = Task.CompletedTask;
        // What the window waits for while a draft is written; the edit before it is not counted
        Time("Draft", _ => writing = window.KeepDraft(), 10, i => session.SetRect("p1-l2", held with { Y = held.Y + 100 + i }));
        window.SaveProject();
        window.Close();

        var document = LargeProject(size / 50, 50);
        long before = GC.GetTotalMemory(true);
        var history = new EditHistory(document);
        for (int i = 0; i < 200; i++) history.Apply(d => d.MoveLayer("p1-l1", 1, 0));
        rows.Add(("History of 200 edits, MB", FormattableString.Invariant($"{(GC.GetTotalMemory(true) - before) / 1048576.0:F1}")));
        GC.KeepAlive(history);
        return rows;
    }
}

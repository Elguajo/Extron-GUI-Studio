using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Editor.Canvas;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Windows;
using SkiaSharp;

internal static partial class Program
{
    const int DenseSteps = 100;
    // Keep the project size fixed while changing the number of layers on the active page.
    static List<(string Name, string Value)> MeasureDense(int size, string dir)
    {
        if (size < 50 || size > 1500 || 3000 % size != 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        var document = LargeProject(3000 / size, size);
        string file = Path.Combine(dir, $"Dense-{size}.jilo");
        ProjectFile.Create(file, document).Dispose();
        var window = new EditorWindow(file) { View = new Camera(.5, 40, 40) };
        var session = window.Session;
        var core = new EditorSession(document);
        var area = new Size(1440, 900);
        window.Measure(area);
        window.Arrange(new Rect(area));
        using var surface = SKSurface.Create(new SKImageInfo(1440, 900));
        var rows = new List<(string, string)>();
        void Paint()
        {
            window.Paint(surface.Canvas);
            surface.Canvas.Flush();
        }
        void Show()
        {
            window.UpdateLayout();
            Paint();
        }
        void Time(string name, Action<int> action, Action<int>? before = null)
        {
            var times = new List<double>();
            long bytes = 0;
            for (int i = 0; i < Warm + DenseSteps; i++)
            {
                before?.Invoke(i);
                long allocated = GC.GetAllocatedBytesForCurrentThread();
                long start = Stopwatch.GetTimestamp();
                action(i);
                double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                if (i < Warm) continue;
                bytes += GC.GetAllocatedBytesForCurrentThread() - allocated;
                times.Add(ms);
            }
            times.Sort();
            rows.Add((name, FormattableString.Invariant($"{times[DenseSteps / 2]:F2} / {times[(int)(DenseSteps * .95)]:F2}; {(double)bytes / DenseSteps / 1048576:F2}")));
        }
        void Move(EditorSession target, int count, Action move, string name)
        {
            var keys = Enumerable.Range(1, count).Select(i => $"p1-l{i}").ToArray();
            target.SelectMany(keys);
            var original = keys.ToDictionary(key => key, target.RectOf);
            var untouched = count < size ? target.RectOf($"p1-l{count + 1}") : (PixelRect?)null;
            Time(name, _ => move());
            if (!target.Selected.SequenceEqual(keys) ||
                keys.Any(key => target.RectOf(key) != original[key] with { X = original[key].X + Warm + DenseSteps }) ||
                untouched is { } rect && target.RectOf($"p1-l{count + 1}") != rect)
                throw new InvalidOperationException("Dense benchmark did not move the selection.");
        }
        Show();
        Time("Select", i => { session.Select($"p1-l{i % 40 + 1}"); Show(); });
        foreach (var (label, count) in new[] { ("1", 1), ("50", 50), ("all", size) })
        {
            Move(core, count, () => core.Nudge(1, 0), $"Core {label}");
            Move(session, count, () => window.EditKey(Key.Right, ModifierKeys.None), $"Window action {label}");
            Move(session, count, () => { window.EditKey(Key.Right, ModifierKeys.None); Show(); }, $"Full step {label}");
        }
        session.Select("p1-l1");
        Time("Paint", _ => Paint());
        session.SelectMany(Enumerable.Range(1, 50).Select(i => $"p1-l{i}").ToArray());
        Show();
        Time("Paint, stable group", _ => Paint());
        Time("Paint after group move", _ => Paint(), _ => window.EditKey(Key.Right, ModifierKeys.None));
        Time("Layout after group move", _ => window.UpdateLayout(), _ => window.EditKey(Key.Right, ModifierKeys.None));
        Time("Select all", _ => { session.SelectAll(); Show(); }, _ => { session.Select("p1-l1"); Show(); });
        session.Select("p1-l1");
        var held = session.RectOf("p1-l1");
        var grab = window.View.ToView(held.X + 5, held.Y + 5);
        window.StartDrag("p1-l1", Grip.None, new Point(grab.X, grab.Y));
        Time("Drag", i => { window.DragTo(new Point(grab.X + 5 + i, grab.Y + 5 + i % 7), ModifierKeys.None); Show(); });
        window.EditKey(Key.Escape, ModifierKeys.None);
        Time("Page switch", i => { session.ShowScreen(i % 2 == 0 ? "p2" : "p1"); Show(); });
        window.Close();
        return rows;
    }
}

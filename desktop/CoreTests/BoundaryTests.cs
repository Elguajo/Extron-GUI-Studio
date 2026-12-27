using System.Reflection;
using Jilo.Studio.Canvas;
using Jilo.Studio.Core;

internal static partial class Program
{
    // 05-008: what lets the window or the graphics API be replaced one day. The core knows neither; the canvas draws
    // with SkiaSharp and does not know how its surface reaches the screen.
    static void CheckBoundaries()
    {
        string[] window = ["PresentationCore", "PresentationFramework", "WindowsBase", "System.Xaml", "System.Windows.Forms", "OpenTK", "GLWpfControl"];
        static List<string> Uses(Assembly assembly, params string[] names) =>
            [.. assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(a => names.Any(n => a == n || a.StartsWith(n + ".", StringComparison.Ordinal)))];

        var core = Uses(typeof(StudioDocument).Assembly, [.. window, "SkiaSharp", "Studio", "Jilo.Studio"]);
        Check(core.Count == 0, $"Core needs no window, no SkiaSharp and no other Studio module{string.Concat(core.Select(a => " " + a))}");
        var canvas = Uses(typeof(CanvasRenderer).Assembly, [.. window, "Studio.Export", "Jilo.Studio"]);
        Check(canvas.Count == 0, $"Canvas needs no WPF, no OpenGL and no export{string.Concat(canvas.Select(a => " " + a))}");
    }
}

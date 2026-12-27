using Extron.Studio.Core;

namespace Extron.Studio.Canvas;

// A gesture held at the edge of the field scrolls it, so a screen outside the window can be reached (05-082).
public static class EdgeScroll
{
    private const double Zone = 48;    // from the edge of the free field inward, in view pixels
    private const double Speed = 1400; // view pixels a second at the edge and beyond it
    private const double Margin = 48;  // left clear behind the last screen, as Fit leaves

    // from: where the button went down. A press near an edge scrolls only once the mouse has gone further out.
    public static Camera Step(EditorSession session, Camera camera, double width, double height, Insets covered,
        (double X, double Y) from, (double X, double Y) at, double milliseconds)
    {
        var placed = SceneLayout.Place(session);
        if (placed.Count == 0) return camera;
        double most = Speed * milliseconds / 1000;
        var first = camera.ToView(placed.Min(p => p.X), placed.Min(p => p.Y));
        var last = camera.ToView(placed.Max(p => p.X) + session.Size.Width, placed.Max(p => p.Y) + session.Size.Height);
        return camera with
        {
            X = camera.X + Shift(covered.Left, width - covered.Right, from.X, at.X, first.X, last.X, most),
            Y = camera.Y + Shift(covered.Top, height - covered.Bottom, from.Y, at.Y, first.Y, last.Y, most)
        };
    }

    // One axis: only toward screens that stand outside the free field, and no further than their edge
    private static double Shift(double near, double far, double from, double at, double first, double last, double most)
    {
        double low = Math.Min(near + Zone, from), high = Math.Max(far - Zone, from);
        if (at > high) return -Math.Clamp(last - (far - Margin), 0, most * Math.Min(1, (at - high) / Zone));
        if (at < low) return Math.Clamp(near + Margin - first, 0, most * Math.Min(1, (low - at) / Zone));
        return 0;
    }
}

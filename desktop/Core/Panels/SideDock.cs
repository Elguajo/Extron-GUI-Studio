namespace Extron.Studio.Core;

public enum DockSide { Left, Right }

// Where a side panel stands (05-015): docked at an edge of the workspace, or floating over the canvas. The rules are
// Illustrator's: near an edge the panel docks, farther it floats.
public static class SideDock
{
    public const double Reach = 24, Gap = 8, Least = 120;

    // The side a panel let go at x docks to; null: it floats. left and right are what the other panel takes there:
    // over it the panel docks beside it.
    public static DockSide? Zone(double x, double room, double left, double right) =>
        x <= left + Reach ? DockSide.Left
        : x >= room - right - Reach ? DockSide.Right
        : null;

    // The corner of a floating panel, so that its head and a part of its body stay in the workspace
    public static (double X, double Y) Keep(double x, double y, double width, double roomX, double roomY) =>
        (Math.Round(Math.Max(Gap, Math.Min(x, roomX - width - Gap))), Math.Round(Math.Max(Gap, Math.Min(y, roomY - Least - Gap))));

    // The height left under the corner
    public static double Height(double y, double roomY) => Math.Max(Least, roomY - y - Gap);
}

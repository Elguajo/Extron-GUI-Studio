namespace Extron.Studio.Core;

public enum DockSide { Left, Right }

// Where a side panel stands (05-015): docked at an edge of the workspace, or floating over the canvas. The rules are
// Illustrator's: near an edge the panel docks, farther it floats.
public static class SideDock
{
    public const double Reach = 24, Gap = 8, Least = 120, Widest = 480, Between = 320;

    // The side a panel let go at x docks to; null: it floats. left and right are what the other panel takes there:
    // over it the panel docks beside it.
    public static DockSide? Zone(double x, double room, double left, double right) =>
        x <= left + Reach ? DockSide.Left
        : x >= room - right - Reach ? DockSide.Right
        : null;

    // Over the other panel, past the strips at its edges where one docks beside it: the two share its place as tabs
    // (05-062). A panel folded to a column has no middle.
    public static bool Over(double x, double y, double left, double top, double width, double height) =>
        x > left + Reach && x < left + width - Reach && y >= top && y <= top + height;

    // The width a panel gets when its edge is pulled to it (05-062): never too narrow for its fields, and two wide panels
    // still leave a part of the canvas between them. usual: the width it has by itself, allowed in any window
    public static double Width(double wanted, double least, double usual, double room) =>
        Math.Round(Math.Clamp(wanted, least, Math.Max(usual, Math.Min(Widest, (room - Between) / 2))));

    // The corner of a floating panel, so that its head and a part of its body stay in the workspace
    public static (double X, double Y) Keep(double x, double y, double width, double roomX, double roomY) =>
        (Math.Round(Math.Max(Gap, Math.Min(x, roomX - width - Gap))), Math.Round(Math.Max(Gap, Math.Min(y, roomY - Least - Gap))));

    // Past the window's edge: there the panel gets a window of its own. A little past it still docks, for the mouse overshoots
    // where another monitor begins.
    public static bool Out(double x, double y, double left, double top, double right, double bottom) =>
        x < left - Reach || x > right + Reach || y < top - Reach || y > bottom + Reach;

    // The height left under the corner
    public static double Height(double y, double roomY) => Math.Max(Least, roomY - y - Gap);
}

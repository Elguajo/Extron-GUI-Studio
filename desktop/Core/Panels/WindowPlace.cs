using System.Text.Json.Serialization;

namespace Editor.Core.Panels;

// A side panel's own window on the screens (05-015), in their pixels: monitors differ in scale. The same record is a
// monitor's free area.
public sealed record WindowPlace(int Left, int Top, int Width, int Height)
{
    public const int Seen = 80;  // so much of the head must be on a monitor to take the window by it

    [JsonIgnore] public int Right => Left + Width;
    [JsonIgnore] public int Bottom => Top + Height;

    // Where the window opens. A monitor may be gone since it was saved: the window then comes whole to the nearest one.
    // While its head can be reached it stays where the user put it, only never larger than the monitor.
    public WindowPlace Keep(IReadOnlyList<WindowPlace> monitors, int head)
    {
        if (monitors.Count == 0) return this;
        var on = monitors.MaxBy(HeadOn)!;
        int HeadOn(WindowPlace area) => Top + head <= area.Top || Top >= area.Bottom - head ? 0 : Math.Max(0, Math.Min(Right, area.Right) - Math.Max(Left, area.Left));
        bool reached = HeadOn(on) >= Math.Min(Seen, Width) && Width > 0;
        if (!reached) on = monitors.MinBy(area => Apart(Left, Right, area.Left, area.Right) + Apart(Top, Bottom, area.Top, area.Bottom))!;
        int width = Math.Clamp(Width, 1, on.Width), height = Math.Clamp(Height, 1, on.Height);
        return reached ? new(Left, Math.Max(Top, on.Top), width, height)
            : new(Math.Clamp(Left, on.Left, on.Right - width), Math.Clamp(Top, on.Top, on.Bottom - height), width, height);
    }

    // One lies on the other, if only by a corner
    public bool Meets(WindowPlace other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    // The distance between two stretches of a line
    private static long Apart(long from, long to, long start, long end) => Math.Max(0, Math.Max(start - to, from - end));
}

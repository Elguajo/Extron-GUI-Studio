using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// A handle of the smart selection: a ring on the object in the slot, or with an axis the bar in the gap behind it. At: view pixels.
public readonly record struct SmartHandle(SKPoint At, int Slot, LayerAxis? Axis = null);

// The pink handles of layers that stand evenly (05-106), as Figma's Smart selection: a ring on each to change the order,
// a bar in each gap to change them all. They show while the mouse is over the selection and keep their size at any zoom.
public static class SmartHandles
{
    // The shorter side of an object that still leaves room to take it by its middle, and of one a bar fits beside
    private const double RingRoom = 28, BarRoom = 20;
    private const double RingReach = 9, BarReach = 12, Around = 8;
    private const float Ring = 6, Bar = 9;  // the ring's radius, half of the bar

    public static SmartHandle? At(EditorSession session, Camera camera, double x, double y)
    {
        if (session.Smart is not { } smart || PageOf(session) is not { } page) return null;
        foreach (var handle in All(smart, camera, page))
        {
            double dx = Math.Abs(x - handle.At.X), dy = Math.Abs(y - handle.At.Y);
            if (handle.Axis is not { } axis)
            {
                if (dx * dx + dy * dy <= RingReach * RingReach) return handle;
                continue;
            }
            // Across a narrow gap it reaches a little over the edges, or a gap of 0 could not be pulled open
            double along = Math.Clamp(smart.Layout.GapAfter(handle.Slot, axis)!.Value * camera.Scale / 2, 4, 8);
            var (near, far) = axis == LayerAxis.Horizontal ? (dx, dy) : (dy, dx);
            if (near <= along && far <= BarReach) return handle;
        }
        return null;
    }

    // A side or a corner of a marked object, which resizes it. A bar beside it comes first: in a narrow gap the two meet.
    public static (int Slot, Grip Grip)? SizeAt(EditorSession session, Camera camera, double x, double y)
    {
        if (session.Marked is not { Count: > 0 } marked || session.Smart is not { } smart || PageOf(session) is not { } page) return null;
        if (At(session, camera, x, y) is not null) return null;
        for (int slot = 0; slot < smart.Count; slot++)
            if (smart.KeysAt(slot).Any(marked.Contains) && SceneLayout.GripOf(CanvasRenderer.ToView(camera, page, smart.FrameAt(slot)), camera.Scale, x, y) is var grip && grip != Grip.None)
                return (slot, grip);
        return null;
    }

    // The frames of the marked objects; places: where a gesture has them now
    internal static IEnumerable<PixelRect> MarkedFrames(EditorSession session, IReadOnlyDictionary<string, PixelRect>? places)
    {
        if (session.Smart is not { } smart) yield break;
        var marked = session.Marked;
        for (int slot = 0; slot < smart.Count; slot++)
            if (smart.KeysAt(slot) is var keys && keys.Any(marked.Contains))
                yield return places is null ? smart.FrameAt(slot) : LayerGeometry.Bounds(keys.Select(key => places[key]))!.Value;
    }

    // Whether they show with the mouse here, so that its next move needs a repaint
    public static bool Near(EditorSession session, Camera camera, double x, double y) =>
        session.Smart is not null && CanvasRenderer.SelectionRect(session, camera, SceneLayout.Place(session)) is { } frame &&
        CanvasRenderer.Inflate(frame, (float)Around).Contains((float)x, (float)y);

    internal static Placed? PageOf(EditorSession session) =>
        session.Selection is { } key && session.OwnerOf(key) is { } owner ? SceneLayout.Place(session).FirstOrDefault(page => page.Screen.Key == owner.Key) : null;

    private static IEnumerable<SmartHandle> All(SmartSelection smart, Camera camera, Placed page)
    {
        for (int slot = 0; slot < smart.Count; slot++)
        {
            var frame = smart.FrameAt(slot);
            foreach (var axis in new[] { LayerAxis.Horizontal, LayerAxis.Vertical })
                if (smart.Layout.Next(slot, axis) is { } next && BarAt(frame, smart.FrameAt(next), axis, camera, page) is { } at) yield return new(at, slot, axis);
            if (Math.Min(frame.Width, frame.Height) * camera.Scale >= RingRoom) yield return new(MiddleOf(frame, camera, page), slot);
        }
    }

    internal static SKPoint MiddleOf(PixelRect frame, Camera camera, Placed page) =>
        camera.ToView(page.X + frame.X + frame.Width / 2.0, page.Y + frame.Y + frame.Height / 2.0);

    // Halfway between two neighbours, in the middle of the side they share. Null: too low for a bar.
    internal static SKPoint? BarAt(PixelRect one, PixelRect next, LayerAxis axis, Camera camera, Placed page)
    {
        bool row = axis == LayerAxis.Horizontal;
        if (Math.Min(row ? one.Height : one.Width, row ? next.Height : next.Width) * camera.Scale < BarRoom) return null;
        static double Shared(int from, int to, int from2, int to2) => (Math.Max(from, from2) + Math.Min(to, to2)) / 2.0;
        return row ? camera.ToView(page.X + (one.Right + next.X) / 2.0, page.Y + Shared(one.Y, one.Bottom, next.Y, next.Bottom))
            : camera.ToView(page.X + Shared(one.X, one.Right, next.X, next.Right), page.Y + (one.Bottom + next.Y) / 2.0);
    }

    // The marked ones show wherever the mouse is: Delete takes only them
    internal static void Draw(SKCanvas canvas, EditorSession session, Camera camera, SKPoint? pointer)
    {
        if (session.Smart is not { } smart || PageOf(session) is not { } page) return;
        var marked = session.Marked;
        if (pointer is { } mouse && Near(session, camera, mouse.X, mouse.Y))
        {
            var held = At(session, camera, mouse.X, mouse.Y);
            foreach (var handle in All(smart, camera, page))
                if (handle.Axis is { } axis) DrawBar(canvas, handle.At, axis, handle == held ? smart.Layout.GapAfter(handle.Slot, axis) : null);
                else DrawRing(canvas, handle.At, full: false, wide: handle == held);
        }
        if (marked.Count == 0) return;
        for (int slot = 0; slot < smart.Count; slot++)
            if (smart.KeysAt(slot).Any(marked.Contains)) DrawRing(canvas, MiddleOf(smart.FrameAt(slot), camera, page), full: true);
    }

    // White round the pink, so that they are seen on any button
    internal static void DrawRing(SKCanvas canvas, SKPoint at, bool full, bool wide = false)
    {
        float radius = wide ? Ring + 1 : Ring;
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true, IsStroke = !full, StrokeWidth = 4 };
        using var pink = new SKPaint { Color = Palette.Handle, IsAntialias = true, IsStroke = !full, StrokeWidth = 2 };
        canvas.DrawCircle(at, full ? radius + 2 : radius, white);
        canvas.DrawCircle(at, full ? radius + 1 : radius, pink);
    }

    // gap: the number beside the bar the mouse holds
    internal static void DrawBar(SKCanvas canvas, SKPoint at, LayerAxis axis, int? gap)
    {
        bool row = axis == LayerAxis.Horizontal;
        float half = gap is null ? 1.5f : 2;
        var bar = row ? new SKRect(at.X - half, at.Y - Bar, at.X + half, at.Y + Bar) : new SKRect(at.X - Bar, at.Y - half, at.X + Bar, at.Y + half);
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var pink = new SKPaint { Color = Palette.Handle, IsAntialias = true };
        canvas.DrawRoundRect(CanvasRenderer.Inflate(bar, 1), 2, 2, white);
        canvas.DrawRoundRect(bar, 1, 1, pink);
        if (gap is not { } pixels) return;
        string label = pixels.ToString(System.Globalization.CultureInfo.InvariantCulture);
        DrawLabel(canvas, label, width => row ? new(at.X, at.Y - Bar - 14) : new(at.X + Bar + 6 + width / 2, at.Y));
    }

    // White on pink. middle: where it goes, by its width
    internal static void DrawLabel(SKCanvas canvas, string text, Func<float, SKPoint> middle)
    {
        var font = CanvasRenderer.Font("Segoe UI", true, 11, subpixel: false);
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true };
        using var pink = new SKPaint { Color = Palette.Handle, IsAntialias = true };
        float width = font.MeasureText(text) + 10;
        var at = middle(width);
        canvas.DrawRoundRect(SKRect.Create(at.X - width / 2, at.Y - 9, width, 18), 3, 3, pink);
        canvas.DrawText(text, at.X, at.Y + 4, SKTextAlign.Center, font, white);
    }
}

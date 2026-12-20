using System.Text.Json.Nodes;
using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// PopkaStudio's look (studio.css :root, stage.js overlay): the field, the accent of selection and links.
public static class Palette
{
    public static readonly SKColor Field = SKColor.Parse("#131416");
    public static readonly SKColor Ring = SKColor.Parse("#1C1D20");
    public static readonly SKColor Accent = SKColor.Parse("#4C8DFF");
    public static readonly SKColor NameActive = SKColor.Parse("#C9CAD0");
    public static readonly SKColor NameOther = SKColor.Parse("#85868D");
    // GUI Designer: a new page is white (KnownColor 164, docs/research/gdl/OBJECT_MODEL.ru.md).
    public static readonly SKColor Page = SKColors.White;
}

// World coordinates are panel pixels with screens placed side by side; the view is the window in DIPs.
public readonly record struct Camera(double Scale, double X, double Y)
{
    public SKPoint ToView(double x, double y) => new((float)(x * Scale + X), (float)(y * Scale + Y));
    public (double X, double Y) ToWorld(double x, double y) => ((x - X) / Scale, (y - Y) / Scale);
}

public sealed record Placed(ScreenView Screen, double X, double Y);

// Room the floating panels take over the field: the fit keeps the screen clear of them.
public readonly record struct Insets(double Left, double Top, double Right, double Bottom);

public static class SceneLayout
{
    // Between screens in Logic (PopkaStudio's GAP is 260 for a 466 px watch; a panel is wider, the names need room).
    public const int Gap = 240;

    // Design and Logic share world coordinates. Only Try isolates the running panel.
    public static IReadOnlyList<Placed> Place(EditorSession session)
    {
        if (session.Trying) return [new Placed(session.Screen(session.TryPage!), 0, 0)];
        int step = session.Size.Width + Gap;
        return session.Screens.Select((screen, i) => new Placed(screen, i * step, 0)).ToList();
    }

    public static Camera Fit(EditorSession session, double width, double height, Insets insets)
    {
        var placed = Place(session);
        double w = placed.Max(p => p.X) + session.Size.Width, h = session.Size.Height;
        double margin = placed.Count > 1 ? 48 : 24;
        double top = placed.Count > 1 ? 40 : 0;  // the screens' names
        double aw = Math.Max(1, width - insets.Left - insets.Right - 2 * margin);
        double ah = Math.Max(1, height - insets.Top - insets.Bottom - 2 * margin - top);
        double scale = Math.Min(aw / w, ah / h);
        double x = insets.Left + margin + (aw - w * scale) / 2;
        double y = insets.Top + margin + top + (ah - h * scale) / 2;
        return new Camera(scale, x, y);
    }

    // The part of the selected layer's frame under a view point (05-003): a corner within 8 px of its square, as
    // stage.js handleAt ((HANDLE + 3) / zoom), or a side within 4 px of its line, as Figma's frame. Inside a small
    // control the sides reach in by a quarter of its size at most, so the middle still moves it.
    public static Grip GripAt(EditorSession session, Camera camera, double vx, double vy)
    {
        // A group has no grips: it is moved, not scaled
        if (!session.CanEdit || session.Selected.Count != 1 || session.Selection is not { } key || session.Layer(key) is not { } layer) return Grip.None;
        var screen = Place(session).FirstOrDefault(p => p.Screen.Key == session.OwnerOf(key)?.Key);
        if (screen is null) return Grip.None;
        var a = camera.ToView(screen.X + layer.X, screen.Y + layer.Y);
        var b = camera.ToView(screen.X + layer.X + layer.Width, screen.Y + layer.Y + layer.Height);
        const double Corner = 8, Side = 4;
        double w = b.X - a.X, h = b.Y - a.Y;
        double inX = Math.Min(Side, w / 4), inY = Math.Min(Side, h / 4);
        double cornerX = Math.Min(Corner, w / 4), cornerY = Math.Min(Corner, h / 4);
        bool nearLeft = vx >= a.X - Corner && vx <= a.X + cornerX, nearRight = vx <= b.X + Corner && vx >= b.X - cornerX;
        bool nearTop = vy >= a.Y - Corner && vy <= a.Y + cornerY, nearBottom = vy <= b.Y + Corner && vy >= b.Y - cornerY;
        if ((nearLeft || nearRight) && (nearTop || nearBottom))
            return (nearLeft ? Grip.Left : Grip.Right) | (nearTop ? Grip.Top : Grip.Bottom);
        bool alongX = vx >= a.X && vx <= b.X, alongY = vy >= a.Y && vy <= b.Y;
        if (alongY && vx >= a.X - Side && vx <= a.X + inX) return Grip.Left;
        if (alongY && vx <= b.X + Side && vx >= b.X - inX) return Grip.Right;
        if (alongX && vy >= a.Y - Side && vy <= a.Y + inY) return Grip.Top;
        if (alongX && vy <= b.Y + Side && vy >= b.Y - inY) return Grip.Bottom;
        return Grip.None;
    }

    // The screen under a view point and the point in that screen's panel pixels.
    public static (ScreenView Screen, double X, double Y)? Hit(EditorSession session, Camera camera, double vx, double vy)
    {
        var (wx, wy) = camera.ToWorld(vx, vy);
        foreach (var p in Place(session))
        {
            double x = wx - p.X, y = wy - p.Y;
            if (x >= 0 && y >= 0 && x < session.Size.Width && y < session.Size.Height) return (p.Screen, x, y);
        }
        return null;
    }
}

public static class CanvasRenderer
{
    private const float Handle = 5;  // stage.js HANDLE

    // dots: PopkaStudio's field (studio.css .viewport): a 1 px dot every 18 px, white at 5.5 %, fixed to the window.
    public static void Draw(SKCanvas canvas, EditorSession session, Camera camera, string? hover, bool dots = false,
        DragPreview? drag = null, MarqueeTool? marquee = null)
    {
        DrawField(canvas, dots);
        var placed = SceneLayout.Place(session);
        var size = session.Size;
        bool logic = session.Mode == EditorMode.Logic && !session.Trying;
        foreach (var p in placed)
        {
            var origin = camera.ToView(p.X, p.Y);
            var rect = SKRect.Create(origin.X, origin.Y, (float)(size.Width * camera.Scale), (float)(size.Height * camera.Scale));
            if ((logic || placed.Count > 1) && p.Screen.Key == session.ActiveScreen)
            {
                // .tile.active: a dark ring 9 px out and a 2 px accent line round it
                using var ring = new SKPaint { Color = Palette.Ring, IsAntialias = true };
                canvas.DrawRect(Inflate(rect, 9), ring);
                using var line = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 2, IsAntialias = true };
                canvas.DrawRect(Inflate(rect, 10), line);
            }
            canvas.Save();
            canvas.ClipRect(rect);
            canvas.Translate(origin.X, origin.Y);
            canvas.Scale((float)camera.Scale);
            DrawScreen(canvas, session, p.Screen, size, drag);
            if (session.Trying && session.TryPopup is { } popup) DrawLayers(canvas, session, session.Screen(popup));
            canvas.Restore();
            if (logic || placed.Count > 1) DrawName(canvas, p.Screen, rect, p.Screen.Key == session.ActiveScreen);
        }
        if (session.Trying) return;
        if (logic) DrawLinks(canvas, session, camera, placed);
        if (drag is not null)
        {
            var target = placed.First(p => p.Screen == drag.Target);
            if (drag.InGap)
            {
                var at = camera.ToView(target.X, target.Y);
                canvas.Save();
                canvas.Translate(at.X, at.Y);
                canvas.Scale((float)camera.Scale);
                drag.DrawMoving(canvas, session);
                canvas.Restore();
            }
            drag.Guides.Draw(canvas, camera, target);
        }
        if (marquee?.Active == true)
        {
            // The frames show what release will select; the selection itself waits until then
            foreach (var key in marquee.Keys) Frame(canvas, session, camera, placed, key, Palette.Accent, 1, false);
            marquee.Draw(canvas, camera);
            return;
        }
        if (hover is not null && !session.IsSelected(hover)) Frame(canvas, session, camera, placed, hover, Palette.Accent.WithAlpha(178), 1, false);
        if (session.Selected.Count > 1) GroupFrame(canvas, session, camera, placed, drag);
        else if (session.Selection is { } selected) Frame(canvas, session, camera, placed, selected, Palette.Accent, 1.5f, !logic, drag);
    }

    public const float DotStep = 18;

    // The field with its dots is fixed to the window, so it is drawn once per surface size and scale and then only
    // copied: thousands of antialiased points took 6 ms of a frame at 1440p; a tiling picture shader took 19 ms.
    [ThreadStatic] private static (SKSizeI Size, SKMatrix Matrix, SKImage Image)? field;

    private static void DrawField(SKCanvas canvas, bool dots)
    {
        if (!dots)
        {
            canvas.Clear(Palette.Field);
            return;
        }
        var size = canvas.DeviceClipBounds.Size;
        var matrix = canvas.TotalMatrix;
        if (field is not { } cached || cached.Size != size || cached.Matrix != matrix)
        {
            field?.Image.Dispose();
            using var surface = SKSurface.Create(new SKImageInfo(size.Width, size.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            surface.Canvas.SetMatrix(matrix);
            surface.Canvas.Clear(Palette.Field);
            DrawDots(surface.Canvas);
            field = cached = (size, matrix, surface.Snapshot());
        }
        canvas.Save();
        canvas.ResetMatrix();
        canvas.DrawImage(cached.Image, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        canvas.Restore();
    }

    private static void DrawDots(SKCanvas canvas)
    {
        var area = canvas.LocalClipBounds;
        var points = new List<SKPoint>();
        for (float y = DotStep / 2; y < area.Bottom; y += DotStep)
            for (float x = DotStep / 2; x < area.Right; x += DotStep)
                points.Add(new SKPoint(x, y));
        using var dot = new SKPaint { Color = SKColors.White.WithAlpha(14), StrokeWidth = 1.6f, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
        canvas.DrawPoints(SKPointMode.Points, points.ToArray(), dot);
    }

    // One screen in its own panel pixels: background, then the layers back to front.
    public static void DrawScreen(SKCanvas canvas, EditorSession session, ScreenView screen, PanelSize size, DragPreview? drag = null)
    {
        using var fill = new SKPaint { Color = ParseColor(screen.Background) ?? Palette.Page };
        canvas.DrawRect(0, 0, size.Width, size.Height, fill);
        if (drag is not null && ReferenceEquals(drag.Screen, screen)) drag.Draw(canvas, session);
        else
        {
            DrawLayers(canvas, session, screen);
            if (drag is not null && ReferenceEquals(drag.Target, screen)) drag.DrawMoving(canvas, session);
        }
    }

    // During a drag the document is unchanged. Record the runs of still and of moving layers once, preserving the
    // stacking order. A frame replays them: a group's runs are shifted, a single layer is drawn with its new geometry.
    public sealed class DragPreview : IDisposable
    {
        private readonly Dictionary<string, LayerView> moving;
        private readonly LayerView? single;
        private readonly List<(bool Moving, SKPicture Picture)> runs = [];
        public ScreenView Screen { get; }
        public ScreenView Target { get; set; }
        public SnapGuides Guides { get; set; }
        public bool InGap { get; set; }
        // The frame around everything that moves: the layer's own rect when it is alone
        public PixelRect Start { get; }
        public PixelRect Rect { get; set; }

        public DragPreview(EditorSession session, params IReadOnlyCollection<string> keys)
        {
            Target = Screen = session.OwnerOf(keys.First()) ?? throw new InvalidOperationException($"Unknown layer '{keys.First()}'.");
            var wanted = keys.ToHashSet(StringComparer.Ordinal);
            moving = Screen.Layers.Where(layer => wanted.Contains(layer.Key)).ToDictionary(layer => layer.Key, StringComparer.Ordinal);
            single = moving.Count == 1 ? moving.Values.First() : null;
            Rect = Start = LayerGeometry.Bounds(moving.Values.Select(layer => layer.Rect))!.Value;
            for (int i = 0; i < Screen.Layers.Count;)
            {
                bool held = moving.ContainsKey(Screen.Layers[i].Key);
                var run = Screen.Layers.Skip(i).TakeWhile(layer => moving.ContainsKey(layer.Key) == held).ToList();
                runs.Add((held, RecordLayers(session, run, held ? Everywhere : null)));
                i += run.Count;
            }
        }

        // A moving layer may start outside the panel and be dragged in, so its picture is not cut to the panel.
        private static readonly SKRect Everywhere = new(-100_000, -100_000, 100_000, 100_000);

        public bool Moves(string key) => moving.ContainsKey(key);

        public PixelRect RectOf(LayerView layer) => single is not null ? Rect
            : layer.Rect with { X = layer.X + Rect.X - Start.X, Y = layer.Y + Rect.Y - Start.Y };

        // Where every moving layer lands, by key
        public Dictionary<string, PixelRect> Rects() => moving.ToDictionary(pair => pair.Key, pair => RectOf(pair.Value), StringComparer.Ordinal);

        internal void DrawMoving(SKCanvas canvas, EditorSession session)
        {
            foreach (var run in runs)
                if (run.Moving) DrawRun(canvas, session, run.Picture);
        }

        private void DrawRun(SKCanvas canvas, EditorSession session, SKPicture picture)
        {
            if (single is not null) DrawLayer(canvas, session, single, Rect);
            else canvas.DrawPicture(picture, Rect.X - Start.X, Rect.Y - Start.Y);
        }

        internal void Draw(SKCanvas canvas, EditorSession session)
        {
            bool here = ReferenceEquals(Target, Screen) && !InGap;
            foreach (var run in runs)
            {
                if (!run.Moving) canvas.DrawPicture(run.Picture);
                else if (here) DrawRun(canvas, session, run.Picture);
            }
        }

        public void Dispose()
        {
            foreach (var run in runs) run.Picture.Dispose();
            runs.Clear();
        }
    }

    // A screen's layers are recorded once into a picture and replayed every frame: panning, zooming and hover redraw
    // the canvas without reading the layers' JSON or shaping text again. A ScreenView is immutable, so the picture
    // belongs to it; what Try changes in it (the pressed button, slider values) is part of the key.
    private sealed record Recorded(string State, SKPicture Picture);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScreenView, Recorded> Pictures = new();

    private static void DrawLayers(SKCanvas canvas, EditorSession session, ScreenView screen)
    {
        string state = LayerState(session, screen);
        if (!Pictures.TryGetValue(screen, out var recorded) || recorded.State != state)
        {
            recorded = new Recorded(state, RecordLayers(session, screen.Layers));
            Pictures.AddOrUpdate(screen, recorded);
        }
        canvas.DrawPicture(recorded.Picture);
    }

    private static SKPicture RecordLayers(EditorSession session, IEnumerable<LayerView> layers, SKRect? bounds = null)
    {
        using var recorder = new SKPictureRecorder();
        var target = recorder.BeginRecording(bounds ?? SKRect.Create(0, 0, session.Size.Width, session.Size.Height));
        foreach (var layer in layers) DrawLayer(target, session, layer);
        return recorder.EndRecording();
    }

    // What of the session the layers' look depends on besides the ScreenView itself.
    private static string LayerState(EditorSession session, ScreenView screen)
    {
        string state = "";
        foreach (var layer in screen.Layers)
        {
            if (layer.Kind == "slider") state += $"{layer.Key}={session.SliderValue(layer.Key):R};";
            else if (layer.Kind == "button" && session.Trying && session.Pressed == layer.Key) state += $"{layer.Key}!;";
        }
        return state;
    }

    private static void DrawLayer(SKCanvas canvas, EditorSession session, LayerView layer, PixelRect? preview = null)
    {
        var geometry = preview ?? layer.Rect;
        var rect = SKRect.Create(geometry.X, geometry.Y, geometry.Width, geometry.Height);
        var data = layer.Data;
        var native = data["native"] as JsonObject;
        switch (layer.Kind)
        {
            case "shape":
            {
                float radius = Number(native?["radius"]);
                bool ellipse = native?["shape"]?.GetValue<string>() == "ellipse";
                using var paint = new SKPaint { Color = ParseColor(Text(data["fillColor"])) ?? SKColors.Gray, IsAntialias = true };
                if (ellipse) canvas.DrawOval(rect, paint); else canvas.DrawRoundRect(rect, radius, radius, paint);
                float thickness = Number(native?["thickness"]);
                if (thickness > 0 && ParseColor(Text(native?["strokeColor"])) is { Alpha: > 0 } stroke)
                {
                    using var line = new SKPaint { Color = stroke, IsStroke = true, StrokeWidth = thickness, IsAntialias = true };
                    var inner = Inflate(rect, -thickness / 2);
                    if (ellipse) canvas.DrawOval(inner, line); else canvas.DrawRoundRect(inner, radius, radius, line);
                }
                break;
            }
            case "label":
                DrawText(canvas, rect, Text(data["text"]), Text(data["textColor"]), Text(data["textAlign"]), data["font"]);
                break;
            case "button":
            {
                string role = session.Trying && session.Pressed == layer.Key ? "pressed" : "normal";
                var state = data["states"]?[role] ?? data["states"]?["normal"];
                float radius = Number(native?["radius"]);
                using var paint = new SKPaint { Color = ParseColor(Text(state?["fill"])) ?? SKColors.Gray, IsAntialias = true };
                canvas.DrawRoundRect(rect, radius, radius, paint);
                DrawText(canvas, rect, Text(state?["text"]), Text(state?["textColor"]), Text(state?["textAlign"]) ?? "middle-center", data["font"]);
                break;
            }
            case "slider":
                DrawSlider(canvas, session, layer, rect, native);
                break;
            default:
            {
                using var line = new SKPaint { Color = Palette.NameOther, IsStroke = true, StrokeWidth = 1, PathEffect = SKPathEffect.CreateDash([4, 3], 0) };
                canvas.DrawRect(rect, line);
                break;
            }
        }
    }

    // GUI Designer's slider: a track, the filled part up to the value and the thumb (E-030 defaults in the sample).
    private static void DrawSlider(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect, JsonObject? native)
    {
        string orientation = Text(layer.Data["orientation"]) ?? "left-to-right";
        bool vertical = orientation is "bottom-to-top" or "top-to-bottom";
        double t = session.SliderValue(layer.Key);
        float track = Number(native?["trackWidth"], 12), radius = Number(native?["radius"], track / 2);
        float tw = Number(native?["thumbWidth"], 26), th = Number(native?["thumbHeight"], 26);
        var bar = vertical
            ? SKRect.Create(rect.MidX - track / 2, rect.Top, track, rect.Height)
            : SKRect.Create(rect.Left, rect.MidY - track / 2, rect.Width, track);
        using var back = new SKPaint { Color = ParseColor(Text(native?["trackColor"])) ?? SKColors.DimGray, IsAntialias = true };
        canvas.DrawRoundRect(bar, radius, radius, back);
        float at = vertical
            ? (float)(orientation == "top-to-bottom" ? rect.Top + t * rect.Height : rect.Bottom - t * rect.Height)
            : (float)(orientation == "right-to-left" ? rect.Right - t * rect.Width : rect.Left + t * rect.Width);
        var filled = vertical
            ? (orientation == "top-to-bottom" ? new SKRect(bar.Left, bar.Top, bar.Right, at) : new SKRect(bar.Left, at, bar.Right, bar.Bottom))
            : (orientation == "right-to-left" ? new SKRect(at, bar.Top, bar.Right, bar.Bottom) : new SKRect(bar.Left, bar.Top, at, bar.Bottom));
        using var fill = new SKPaint { Color = ParseColor(Text(layer.Data["fillColor"])) ?? Palette.Accent, IsAntialias = true };
        canvas.DrawRoundRect(filled, radius, radius, fill);
        var thumb = vertical ? SKRect.Create(rect.MidX - tw / 2, at - th / 2, tw, th) : SKRect.Create(at - tw / 2, rect.MidY - th / 2, tw, th);
        using var knob = new SKPaint { Color = ParseColor(Text(native?["thumbColor"])) ?? SKColors.White, IsAntialias = true };
        if (Text(native?["thumbType"]) == "ellipse") canvas.DrawOval(thumb, knob); else canvas.DrawRect(thumb, knob);
    }

    private static void DrawText(SKCanvas canvas, SKRect rect, string? text, string? color, string? align, JsonNode? font)
    {
        if (string.IsNullOrEmpty(text)) return;
        string family = Text(font?["family"]) ?? "Arial";
        bool bold = font?["bold"]?.GetValue<bool>() == true;
        var skFont = Font(family, bold, Number(font?["size"], 14), subpixel: true);
        using var paint = new SKPaint { Color = ParseColor(color) ?? SKColors.Black, IsAntialias = true };
        var parts = (align ?? "middle-left").Split('-');
        string vertical = parts[0], horizontal = parts.Length > 1 ? parts[1] : "left";
        const float pad = 4;
        var (textAlign, x) = horizontal switch
        {
            "center" => (SKTextAlign.Center, rect.MidX),
            "right" => (SKTextAlign.Right, rect.Right - pad),
            _ => (SKTextAlign.Left, rect.Left + pad)
        };
        var m = skFont.Metrics;
        float y = vertical switch
        {
            "top" => rect.Top + pad - m.Ascent,
            "bottom" => rect.Bottom - pad - m.Descent,
            _ => rect.MidY - (m.Ascent + m.Descent) / 2
        };
        canvas.DrawText(text, x, y, textAlign, skFont, paint);
    }

    // The screen's name above it (stage.js drawName: 600, 12.5 px; the picked one brighter).
    private static void DrawName(SKCanvas canvas, ScreenView screen, SKRect rect, bool active)
    {
        var font = Font("Segoe UI", true, 12.5f, subpixel: false);
        using var paint = new SKPaint { Color = active ? Palette.NameActive : Palette.NameOther, IsAntialias = true };
        string name = screen.Kind switch { ScreenKind.Popup => $"{screen.Name} · popup", ScreenKind.Offline => screen.Name, _ => screen.Name };
        canvas.DrawText(name, rect.MidX, rect.Top - 24, SKTextAlign.Center, font, paint);
    }

    private static SKRect? LayerRect(EditorSession session, Camera camera, IReadOnlyList<Placed> placed, string key,
        DragPreview? drag = null)
    {
        var owner = session.OwnerOf(key);
        bool moves = drag?.Moves(key) == true;
        var p = placed.FirstOrDefault(item => item.Screen.Key == (moves ? drag!.Target.Key : owner?.Key));
        if (p is null || owner?.Layers.FirstOrDefault(item => item.Key == key) is not { } layer) return null;
        return ToView(camera, p, moves && ReferenceEquals(drag!.Screen, owner) ? drag.RectOf(layer) : layer.Rect);
    }

    private static SKRect ToView(Camera camera, Placed page, PixelRect rect)
    {
        var a = camera.ToView(page.X + rect.X, page.Y + rect.Y);
        var b = camera.ToView(page.X + rect.Right, page.Y + rect.Bottom);
        return new SKRect(a.X, a.Y, b.X, b.Y);
    }

    // Several selected layers: a thin frame on each and one around them all, as Figma. No corners: a group is not scaled.
    private static void GroupFrame(SKCanvas canvas, EditorSession session, Camera camera, IReadOnlyList<Placed> placed, DragPreview? drag)
    {
        var layers = session.SelectedLayers;
        string? page = drag?.Target.Key ?? session.OwnerOf(session.Selection!)?.Key;
        if (layers.Count == 0 || placed.FirstOrDefault(item => item.Screen.Key == page) is not { } p) return;
        using var thin = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 1, IsAntialias = true };
        foreach (var layer in layers) canvas.DrawRect(ToView(camera, p, drag?.RectOf(layer) ?? layer.Rect), thin);
        using var line = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 1.5f, IsAntialias = true };
        canvas.DrawRect(ToView(camera, p, drag?.Rect ?? session.SelectionBounds!.Value), line);
    }

    // The selected layer: a 1.5 px accent frame and, in Design, white corners; hover: a thin frame (stage.js frame).
    private static void Frame(SKCanvas canvas, EditorSession session, Camera camera, IReadOnlyList<Placed> placed,
        string key, SKColor color, float width, bool corners, DragPreview? drag = null)
    {
        if (LayerRect(session, camera, placed, key, drag) is not { } r) return;
        using var line = new SKPaint { Color = color, IsStroke = true, StrokeWidth = width, IsAntialias = true };
        canvas.DrawRect(r, line);
        if (!corners) return;
        using var white = new SKPaint { Color = SKColors.White };
        using var edge = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 1 };
        foreach (var (x, y) in new[] { (r.Left, r.Top), (r.Right, r.Top), (r.Right, r.Bottom), (r.Left, r.Bottom) })
        {
            var h = SKRect.Create(x - Handle / 2, y - Handle / 2, Handle, Handle);
            canvas.DrawRect(h, white);
            canvas.DrawRect(h, edge);
        }
    }

    // Logic: one blue curve per link, as Figma's prototype connections (stage.js computeArcs, arc): out of the side
    // of the button facing the screen it opens, into that screen's ring; a white dot at the button, an arrow at the end.
    private static void DrawLinks(SKCanvas canvas, EditorSession session, Camera camera, IReadOnlyList<Placed> placed)
    {
        if (session.Document.Behavior is not { } graph) return;
        var size = session.Size;
        foreach (var link in graph.Links)
        {
            var target = placed.FirstOrDefault(p => p.Screen.Key == link.Target);
            if (target is null || LayerRect(session, camera, placed, link.Source) is not { } b) continue;
            var t0 = camera.ToView(target.X, target.Y);
            var t1 = camera.ToView(target.X + size.Width, target.Y + size.Height);
            var screen = new SKRect(t0.X - 10, t0.Y - 10, t1.X + 10, t1.Y + 10);
            bool right = screen.MidX >= b.MidX;
            var start = new SKPoint(right ? b.Right + 8 : b.Left - 8, b.MidY);
            var startDir = new SKPoint(right ? 1 : -1, 0);
            var (end, endDir) = Ring(screen, start);
            float k = Math.Max(60, 0.42f * SKPoint.Distance(start, end));
            using var curve = new SKPathBuilder();
            curve.MoveTo(start);
            curve.CubicTo(start.X + startDir.X * k, start.Y + startDir.Y * k, end.X + endDir.X * k, end.Y + endDir.Y * k, end.X, end.Y);
            using var path = curve.Detach();
            bool on = session.Selection == link.Source;
            using var line = new SKPaint { Color = Palette.Accent.WithAlpha(on ? (byte)255 : (byte)204), IsStroke = true, StrokeWidth = on ? 2.5f : 1.75f, IsAntialias = true };
            canvas.DrawPath(path, line);
            // The arrow along the curve's last part
            var c2 = new SKPoint(end.X + endDir.X * k, end.Y + endDir.Y * k);
            float angle = MathF.Atan2(end.Y - c2.Y, end.X - c2.X), al = on ? 12 : 10;
            using var tip = new SKPathBuilder();
            tip.MoveTo(end);
            tip.LineTo(end.X - al * MathF.Cos(angle - 0.5f), end.Y - al * MathF.Sin(angle - 0.5f));
            tip.LineTo(end.X - al * MathF.Cos(angle + 0.5f), end.Y - al * MathF.Sin(angle + 0.5f));
            tip.Close();
            using var head = tip.Detach();
            using var arrow = new SKPaint { Color = line.Color, IsAntialias = true };
            canvas.DrawPath(head, arrow);
            using var dot = new SKPaint { Color = SKColors.White, IsAntialias = true };
            canvas.DrawCircle(start, on ? 4.5f : 3.5f, dot);
            using var dotLine = new SKPaint { Color = line.Color, IsStroke = true, StrokeWidth = 1.5f, IsAntialias = true };
            canvas.DrawCircle(start, on ? 4.5f : 3.5f, dotLine);
        }
    }

    // Where a ray from the screen's middle toward a point leaves the frame, never straight from above (the name is
    // there): at least 40° to the side, as stage.js ring does; the curve comes in square to that edge.
    private static (SKPoint Point, SKPoint Dir) Ring(SKRect screen, SKPoint toward)
    {
        var c = new SKPoint(screen.MidX, screen.MidY);
        double up = -Math.PI / 2, a = Math.Atan2(toward.Y - c.Y, toward.X - c.X);
        if (Math.Abs(a - up) < 0.7) a = up + (a <= up ? -0.7 : 0.7);
        double dx = Math.Cos(a), dy = Math.Sin(a), hw = screen.Width / 2, hh = screen.Height / 2;
        double k = Math.Min(hw / Math.Max(Math.Abs(dx), 1e-6), hh / Math.Max(Math.Abs(dy), 1e-6));
        var p = new SKPoint((float)(c.X + dx * k), (float)(c.Y + dy * k));
        var dir = Math.Abs(dx) * hh > Math.Abs(dy) * hw ? new SKPoint(Math.Sign(dx), 0) : new SKPoint(0, Math.Sign(dy));
        return (p, dir);
    }

    // Looking a family up in the system's fonts is the slow part of text; each typeface and font is made once.
    // Kept for the process: a project uses a handful of families and sizes.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, bool, float, bool), SKFont> Fonts = new();

    private static SKFont Font(string family, bool bold, float size, bool subpixel) =>
        Fonts.GetOrAdd((family, bold, size, subpixel), key =>
            new SKFont(SKTypeface.FromFamilyName(key.Item1, key.Item2 ? SKFontStyle.Bold : SKFontStyle.Normal), key.Item3)
            { Edging = SKFontEdging.Antialias, Subpixel = key.Item4 });

    private static SKRect Inflate(SKRect r, float d) => new(r.Left - d, r.Top - d, r.Right + d, r.Bottom + d);

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static float Number(JsonNode? node, float fallback = 0) =>
        node is JsonValue v && v.TryGetValue<double>(out var d) ? (float)d : fallback;

    // "#RRGGBB" or "#AARRGGBB", as the document stores them.
    public static SKColor? ParseColor(string? value) => value is not null && SKColor.TryParse(value, out var color) ? color : null;
}

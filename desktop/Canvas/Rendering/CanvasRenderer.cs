using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// The editor's colours on the canvas. Dots: the field's grid. PageLine: round a page, where the field is nearly as light.
// Halo: under the links, where a dark page would swallow the accent. A transparent one is not drawn.
public sealed record CanvasColors(SKColor Field, SKColor Dots, SKColor Ring, SKColor Accent, SKColor NameActive, SKColor NameOther,
    SKColor PageLine = default, SKColor Halo = default)
{
    // PopkaStudio's look (studio.css :root, stage.js overlay)
    public static readonly CanvasColors Dark = new(SKColor.Parse("#131416"), SKColors.White.WithAlpha(14), SKColor.Parse("#1C1D20"),
        SKColor.Parse("#4C8DFF"), SKColor.Parse("#C9CAD0"), SKColor.Parse("#85868D"));
    // The site's (05-049)
    public static readonly CanvasColors Light = new(SKColor.Parse("#F7F7F9"), SKColor.Parse("#240D0D12"), SKColor.Parse("#FFFFFF"),
        SKColor.Parse("#4143F6"), SKColor.Parse("#0D0D12"), SKColor.Parse("#606270"), SKColor.Parse("#260D0D12"), SKColor.Parse("#CCFFFFFF"));
}

public static class Palette
{
    private static CanvasColors now = CanvasColors.Dark;
    public static void Use(CanvasColors colors) => now = colors;

    public static SKColor Field => now.Field;
    public static SKColor Dots => now.Dots;
    public static SKColor Ring => now.Ring;
    public static SKColor Accent => now.Accent;
    public static SKColor NameActive => now.NameActive;
    public static SKColor NameOther => now.NameOther;
    public static SKColor PageLine => now.PageLine;
    public static SKColor Halo => now.Halo;

    // The frames of hover, selection and the marquee, in both themes (05-066): the light theme's accent sinks into a dark
    // button at 1.6:1, this one reads at 3:1 there and on a white page, so the line needs nothing under it.
    public static readonly SKColor Frame = SKColor.Parse("#4C8DFF");

    // The handles of a smart selection (05-106), with a white number on it at 4.7:1
    public static readonly SKColor Handle = SKColor.Parse("#D91C86");

    // What a layer without its own colour is drawn with. These belong to the project's picture, not to the theme.
    public static readonly SKColor Level = SKColor.Parse("#4C8DFF");
    public static readonly SKColor Unknown = SKColor.Parse("#85868D");
    // GUI Designer: a new page is white (KnownColor 164, docs/research/gdl/OBJECT_MODEL.ru.md).
    public static readonly SKColor Page = SKColors.White;
}

// World coordinates are panel pixels with the screens where ScreenMap has them; the view is the window in DIPs.
public readonly record struct Camera(double Scale, double X, double Y)
{
    public SKPoint ToView(double x, double y) => new((float)(x * Scale + X), (float)(y * Scale + Y));
    public (double X, double Y) ToWorld(double x, double y) => ((x - X) / Scale, (y - Y) / Scale);
    // Another scale with this point of the window kept in place
    public Camera ZoomedAt(double scale, double x, double y) => new(scale, x - (x - X) * scale / Scale, y - (y - Y) * scale / Scale);
}

public sealed record Placed(ScreenView Screen, double X, double Y);

// Room the floating panels take over the field: the fit keeps the screen clear of them.
public readonly record struct Insets(double Left, double Top, double Right, double Bottom);

public static class SceneLayout
{
    public const int Gap = ScreenMap.Gap;

    // Design and Logic share world coordinates. Only Try isolates the running panel.
    public static IReadOnlyList<Placed> Place(EditorSession session)
    {
        if (session.Trying) return [new Placed(session.Screen(session.TryPage!), 0, 0)];
        if (session.Blank) return [];
        var places = session.Places;
        return session.Screens.Select(screen => new Placed(screen, places[screen.Key].X, places[screen.Key].Y)).ToList();
    }

    // The screen whose name is under a view point. Between neighbours each name has its half of the gap.
    public static ScreenView? NameAt(EditorSession session, Camera camera, double x, double y)
    {
        if (session.Trying || session.Screens.Count < 2) return null;
        var placed = Place(session);
        var (worldX, worldY) = camera.ToWorld(x, y);
        if (placed.Any(page => worldX >= page.X && worldY >= page.Y && worldX < page.X + session.Size.Width && worldY < page.Y + session.Size.Height)) return null;
        foreach (var page in placed)
        {
            if (NameLift(session, camera, placed, page) is not { } lift) continue;
            var top = camera.ToView(page.X + session.Size.Width / 2.0, page.Y);
            if (Math.Abs(y - top.Y + lift + 4) <= 12 && Math.Abs(x - top.X) <= Math.Min(110, camera.Scale * (session.Size.Width + Gap) / 2)) return page.Screen;
        }
        return null;
    }

    // The room between the current screen and the line round it: 9 px, less while the map is seen small, or it would
    // take the place of the names (05-102)
    public static double FrameRoom(Camera camera) => Math.Clamp(Gap * camera.Scale / 4, 3, 9);

    // How far above its screen a name stands, in view units. It keeps its size at any zoom, so under another screen it
    // comes closer to its own, clear of the frame of the current one. Null: no room for it at all (05-102).
    public static double? NameLift(EditorSession session, Camera camera, IReadOnlyList<Placed> placed, Placed page)
    {
        const double usual = 24, letters = 11, least = 4;
        double frame = FrameRoom(camera) + 2, lift = usual;
        foreach (var other in placed)
            if (other.Y < page.Y && Math.Abs(other.X - page.X) < session.Size.Width)
                lift = Math.Min(lift, (page.Y - other.Y - session.Size.Height) * camera.Scale - letters - (Current(other) ? frame : 0));
        return lift >= least + (Current(page) ? frame : 0) ? lift : null;

        bool Current(Placed one) => one.Screen.Key == session.ActiveScreen;
    }

    // How wide a name may be: clear of the next name and of the frame of a screen beside it
    public static double NameWidth(EditorSession session, Camera camera) =>
        Math.Min((session.Size.Width + Gap) * camera.Scale - 6, (session.Size.Width + 2 * Gap) * camera.Scale - 22);

    public static Camera Fit(EditorSession session, double width, double height, Insets insets)
    {
        var placed = Place(session);
        if (placed.Count == 0) return new Camera(1, 0, 0);
        double left = placed.Min(p => p.X), above = placed.Min(p => p.Y);
        double w = placed.Max(p => p.X) + session.Size.Width - left, h = placed.Max(p => p.Y) + session.Size.Height - above;
        double margin = placed.Count > 1 ? 48 : 24;
        double top = placed.Count > 1 ? 40 : 0;  // the screens' names
        double aw = Math.Max(1, width - insets.Left - insets.Right - 2 * margin);
        double ah = Math.Max(1, height - insets.Top - insets.Bottom - 2 * margin - top);
        double scale = Math.Min(aw / w, ah / h);
        double x = insets.Left + margin + (aw - w * scale) / 2;
        double y = insets.Top + margin + top + (ah - h * scale) / 2;
        return new Camera(scale, x - left * scale, y - above * scale);
    }

    // The part of the selection's frame under a view point (05-003): a corner within 8 px of it or anywhere on its
    // point (05-060), or a side within 4 px of its line, as Figma's frame. Inside a small
    // control the sides reach in by a quarter of its size at most, so the middle still moves it.
    public static Grip GripAt(EditorSession session, Camera camera, double vx, double vy)
    {
        // Marked ones in an even row are held by their own frames, not by the common one (05-106)
        if (session.Marked.Count > 0) return SmartHandles.SizeAt(session, camera, vx, vy)?.Grip ?? Grip.None;
        // Several layers are held by their common frame (05-061)
        if (!session.CanEdit || session.SelectionLocked || session.Selection is not { } key || session.SelectionBounds is not { } frame) return Grip.None;
        var screen = Place(session).FirstOrDefault(p => p.Screen.Key == session.OwnerOf(key)?.Key);
        if (screen is null) return Grip.None;
        var a = camera.ToView(screen.X + frame.X, screen.Y + frame.Y);
        var b = camera.ToView(screen.X + frame.Right, screen.Y + frame.Bottom);
        return GripOf(new(a.X, a.Y, b.X, b.Y), camera.Scale, vx, vy);
    }

    // The same for one frame, in view pixels
    internal static Grip GripOf(SKRect frame, double scale, double vx, double vy)
    {
        SKPoint a = new(frame.Left, frame.Top), b = new(frame.Right, frame.Bottom);
        const double Side = 4;
        double w = b.X - a.X, h = b.Y - a.Y;
        double Corner = Math.Max(8, FramePoints.Size(scale, Math.Min(w, h), 0) / 2);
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

    // The canvas with the gesture under way, whichever tool it is: the tool says what it changes and draws the rest over.
    public static void Draw(SKCanvas canvas, EditorSession session, Camera camera, ICanvasTool? tool, string? hover, bool dots, string? linkEnd,
        SKPoint? pointer = null, OutlineLook? outlines = null)
    {
        Draw(canvas, session, camera, hover, dots, tool?.Preview, linkEnd, tool?.PulledLink, frames: tool?.HidesFrames != true, pointer, outlines);
        tool?.DrawOver(canvas, camera);
    }

    // linkEnd: the link whose end is under the mouse. pulledLink: its end is being dragged, so its tool draws it.
    // frames: the hover and selection frames. pointer: the mouse when it can take a corner of the selection.
    // dots: PopkaStudio's field (studio.css .viewport): a 1 px dot every 18 px, white at 5.5 %, fixed to the window.
    // outlines: Design shows the layers in lines (OutlineView), null in their colours. Logic and Try always look as they are.
    public static void Draw(SKCanvas canvas, EditorSession session, Camera camera, string? hover, bool dots = false,
        DragPreview? drag = null, string? linkEnd = null, string? pulledLink = null, bool frames = true, SKPoint? pointer = null,
        OutlineLook? outlines = null)
    {
        DrawField(canvas, dots);
        var placed = SceneLayout.Place(session);
        var size = session.Size;
        bool logic = session.Mode == EditorMode.Logic && !session.Trying;
        if (!OutlineView.Works(session)) outlines = null;
        float pixels = canvas.TotalMatrix.ScaleX;
        foreach (var p in placed)
        {
            var origin = camera.ToView(p.X, p.Y);
            var rect = SKRect.Create(origin.X, origin.Y, (float)(size.Width * camera.Scale), (float)(size.Height * camera.Scale));
            if ((logic || placed.Count > 1) && p.Screen.Key == session.ActiveScreen)
            {
                // .tile.active: a dark ring 9 px out and a 2 px accent line round it
                float room = (float)SceneLayout.FrameRoom(camera);
                using var ring = new SKPaint { Color = Palette.Ring, IsAntialias = true };
                canvas.DrawRect(Inflate(rect, room), ring);
                using var line = new SKPaint { Color = Palette.Accent, IsStroke = true, StrokeWidth = 2, IsAntialias = true };
                canvas.DrawRect(Inflate(rect, room + 1), line);
            }
            if (Palette.PageLine.Alpha > 0)
            {
                using var edge = new SKPaint { Color = Palette.PageLine, IsStroke = true, StrokeWidth = 1, IsAntialias = true };
                canvas.DrawRect(Inflate(rect, 0.5f), edge);
            }
            // A page outside the window is neither recorded nor replayed (05-019)
            if (!canvas.QuickReject(rect))
            {
                canvas.Save();
                canvas.ClipRect(rect);
                canvas.Translate(origin.X, origin.Y);
                canvas.Scale((float)camera.Scale);
                bool touchedByDrag = drag is not null && (ReferenceEquals(drag.Screen, p.Screen) || ReferenceEquals(drag.Target, p.Screen));
                if (outlines is not null)
                {
                    using var page = new SKPaint { Color = Palette.Ring };
                    canvas.DrawRect(0, 0, size.Width, size.Height, page);
                }
                else if (!logic && !session.Trying && !touchedByDrag && p.Screen.Layers.Count >= 256 &&
                    session.ShownState == "normal" && session.TextEdited is null && (ParseColor(p.Screen.Background) ?? Palette.Page).Alpha == 255)
                    DrawStablePage(canvas, session, p.Screen, size);
                else DrawScreen(canvas, session, p.Screen, size, drag);
                if (session.Trying && session.TryPopup is { } popup) DrawLayers(canvas, session, session.Screen(popup));
                canvas.Restore();
            }
            if ((logic || placed.Count > 1) && SceneLayout.NameLift(session, camera, placed, p) is { } lift)
                DrawName(canvas, p.Screen, rect.MidX, rect.Top - (float)lift, (float)SceneLayout.NameWidth(session, camera), p.Screen.Key == session.ActiveScreen);
        }
        // Over all the pages: a layer may stand out of its own onto the next
        if (outlines is not null)
            foreach (var p in placed) In(p, () => OutlineView.DrawScreen(canvas, session, p.Screen, drag, pixels, outlines));
        if (session.Trying) return;
        if (logic) LinkCurves.Draw(canvas, session, camera, placed, linkEnd, pulledLink);
        if (drag is not null)
        {
            var target = placed.First(p => p.Screen == drag.Target);
            if (drag.InGap)
            {
                In(target, () =>
                {
                    if (outlines is not null) OutlineView.DrawMoving(canvas, session, drag, pixels, outlines); else drag.DrawMoving(canvas, session);
                });
            }
            drag.Guides.Draw(canvas, camera, target);
        }
        if (!frames) return;
        // What a click would take: a grouped layer with its group
        if (hover is not null && !session.IsSelected(hover))
            foreach (string key in session.Reach(hover)) Frame(canvas, session, camera, placed, key, ThinLine, false);
        if (session.Selected.Count > 1)
        {
            GroupFrame(canvas, session, camera, placed, drag, pointer);
            if (drag is null) SmartHandles.Draw(canvas, session, camera, pointer);
        }
        else if (session.Selection is { } selected) Frame(canvas, session, camera, placed, selected, FrameLine,
            !logic && !session.SelectionLocked && session.TextEdited is null, drag, pointer);  // no corners round words being typed

        // In the panel pixels of a page, not cut to it
        void In(Placed page, Action draw)
        {
            var at = camera.ToView(page.X, page.Y);
            canvas.Save();
            canvas.Translate(at.X, at.Y);
            canvas.Scale((float)camera.Scale);
            draw();
            canvas.Restore();
        }
    }

    public const float DotStep = 18;

    // The field with its dots is fixed to the window, so it is drawn once per surface size and scale and then only
    // copied: thousands of antialiased points took 6 ms of a frame at 1440p; a tiling picture shader took 19 ms.
    [ThreadStatic] private static (SKSizeI Size, SKMatrix Matrix, SKColor Color, SKImage Image)? field;

    private static void DrawField(SKCanvas canvas, bool dots)
    {
        if (!dots)
        {
            canvas.Clear(Palette.Field);
            return;
        }
        var size = canvas.DeviceClipBounds.Size;
        var matrix = canvas.TotalMatrix;
        if (field is not { } cached || cached.Size != size || cached.Matrix != matrix || cached.Color != Palette.Field)
        {
            field?.Image.Dispose();
            using var surface = SKSurface.Create(new SKImageInfo(size.Width, size.Height, SKImageInfo.PlatformColorType, SKAlphaType.Premul));
            surface.Canvas.SetMatrix(matrix);
            surface.Canvas.Clear(Palette.Field);
            DrawDots(surface.Canvas);
            field = cached = (size, matrix, Palette.Field, surface.Snapshot());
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
        using var dot = new SKPaint { Color = Palette.Dots, StrokeWidth = 1.6f, StrokeCap = SKStrokeCap.Round, IsAntialias = true };
        canvas.DrawPoints(SKPointMode.Points, points.ToArray(), dot);
    }

    // One screen in its own panel pixels: background, then the layers back to front.
    public static void DrawScreen(SKCanvas canvas, EditorSession session, ScreenView screen, CanvasSize size, DragPreview? drag = null)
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
    // stacking order. A frame replays them: a moved group's runs are shifted, a layer whose size may change is drawn anew.
    public sealed class DragPreview : IDisposable
    {
        private readonly Dictionary<string, LayerView> moving;
        private readonly List<(bool Moving, SKPicture Picture, List<LayerView> Layers)> runs = [];
        private Dictionary<string, PixelRect> places = [];
        private PixelRect rect;
        private bool apart;  // each has a place of its own, not the group's
        public ScreenView Screen { get; }
        public ScreenView Target { get; set; }
        public SnapGuides Guides { get; set; }
        public bool InGap { get; set; }
        // Copies move, the layers stay where they are drawn (05-070)
        public bool Copies { get; init; }
        // The frame around everything that moves: the layer's own rect when it is alone
        public PixelRect Start { get; }
        public PixelRect Rect
        {
            get => rect;
            set
            {
                rect = value;
                apart = false;
                places = moving.Keys.Zip(LayerGeometry.Scale([.. moving.Values.Select(layer => layer.Rect)], value)).ToDictionary(pair => pair.First, pair => pair.Second, StringComparer.Ordinal);
            }
        }

        // Every layer where it is told, not as the group's frame takes it (05-106)
        internal void Place(IReadOnlyDictionary<string, PixelRect> rects)
        {
            places = new(rects, StringComparer.Ordinal);
            rect = LayerGeometry.Bounds(places.Values)!.Value;
            apart = true;
        }

        public DragPreview(EditorSession session, params IReadOnlyCollection<string> keys)
        {
            Target = Screen = session.OwnerOf(keys.First()) ?? throw new InvalidOperationException($"Unknown layer '{keys.First()}'.");
            var wanted = keys.ToHashSet(StringComparer.Ordinal);
            moving = Screen.Layers.Where(layer => wanted.Contains(layer.Key)).ToDictionary(layer => layer.Key, StringComparer.Ordinal);
            Rect = Start = LayerGeometry.Bounds(moving.Values.Select(layer => layer.Rect))!.Value;
            for (int i = 0; i < Screen.Layers.Count;)
            {
                bool held = moving.ContainsKey(Screen.Layers[i].Key);
                var run = Screen.Layers.Skip(i).TakeWhile(layer => moving.ContainsKey(layer.Key) == held).ToList();
                runs.Add((held, RecordLayers(session, run, held ? Everywhere : null), run));
                i += run.Count;
            }
        }

        // A moving layer may start outside the panel and be dragged in, so its picture is not cut to the panel.
        private static readonly SKRect Everywhere = new(-100_000, -100_000, 100_000, 100_000);

        public bool Moves(string key) => moving.ContainsKey(key);

        public PixelRect RectOf(LayerView layer) => places[layer.Key];

        // Where every moving layer lands, by key
        public IReadOnlyDictionary<string, PixelRect> Rects() => places;

        internal void DrawMoving(SKCanvas canvas, EditorSession session)
        {
            foreach (var run in runs)
                if (run.Moving) DrawRun(canvas, session, run.Picture, run.Layers);
        }

        private void DrawRun(SKCanvas canvas, EditorSession session, SKPicture picture, List<LayerView> layers)
        {
            if (moving.Count > 1 && !apart && (Rect.Width, Rect.Height) == (Start.Width, Start.Height)) canvas.DrawPicture(picture, (float)(Rect.X - Start.X), (float)(Rect.Y - Start.Y));
            else foreach (var layer in layers) LayerPainters.Draw(canvas, session, layer, RectOf(layer));
        }

        internal void Draw(SKCanvas canvas, EditorSession session)
        {
            bool here = ReferenceEquals(Target, Screen) && !InGap;
            int front = runs.FindLastIndex(run => run.Moving);
            for (int i = 0; i < runs.Count; i++)
            {
                if (!runs[i].Moving || Copies) canvas.DrawPicture(runs[i].Picture);
                else if (here) DrawRun(canvas, session, runs[i].Picture, runs[i].Layers);
                // Where the document will have them: right above the front one
                if (Copies && here && i == front) DrawMoving(canvas, session);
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
    // belongs to it; what changes in it without an edit (the pressed button and slider values in Try, the state shown in Design) is part of the key.
    private sealed record Recorded(string State, SKPicture Picture);

    // At most four visible dense pages per render target, at the exact device transform and clip.
    // Capture only after two identical frames so continuous editing does not copy the framebuffer.
    private sealed class StablePage
    {
        public ScreenView? Screen;
        public SKMatrix Matrix;
        public SKRectI Clip;
        public SKImage? Image;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SKSurface, Dictionary<string, StablePage>> StablePages = new();

    // The surface goes away: its pages go with it, at once and on this thread. On the GPU they are textures of its
    // context, which a garbage collection would free from another thread or after the context.
    public static void Forget(SKSurface surface)
    {
        if (!StablePages.TryGetValue(surface, out var pages)) return;
        foreach (var page in pages.Values) page.Image?.Dispose();
        StablePages.Remove(surface);
    }

    private static void DrawStablePage(SKCanvas canvas, EditorSession session, ScreenView screen, CanvasSize size)
    {
        var surface = canvas.Surface;
        if (surface is null)
        {
            DrawScreen(canvas, session, screen, size);
            return;
        }
        var matrix = canvas.TotalMatrix;
        var clip = canvas.DeviceClipBounds;
        var pages = StablePages.GetValue(surface, _ => new Dictionary<string, StablePage>(StringComparer.Ordinal));
        if (!pages.TryGetValue(screen.Key, out var cached))
        {
            if (pages.Count == 4)
            {
                var oldest = pages.First();
                oldest.Value.Image?.Dispose();
                pages.Remove(oldest.Key);
            }
            pages.Add(screen.Key, cached = new StablePage());
        }
        bool same = ReferenceEquals(cached.Screen, screen) && cached.Matrix == matrix && cached.Clip == clip;
        if (same && cached.Image is { } image)
        {
            canvas.Save();
            canvas.ResetMatrix();
            canvas.DrawImage(image, clip.Left, clip.Top, new SKSamplingOptions(SKFilterMode.Nearest));
            canvas.Restore();
            return;
        }
        cached.Image?.Dispose();
        cached.Image = null;
        cached.Screen = screen;
        cached.Matrix = matrix;
        cached.Clip = clip;
        DrawScreen(canvas, session, screen, size);
        if (same && clip.Width > 0 && clip.Height > 0 && (long)clip.Width * clip.Height <= 4_000_000)
            cached.Image = surface.Snapshot(clip);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<ScreenView, Recorded> Pictures = new();
    private sealed record LayerBlock(CanvasSize Size, LayerView[] Layers, SKPicture Picture);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<LayerView, LayerBlock> Blocks = new();

    private static void DrawLayers(SKCanvas canvas, EditorSession session, ScreenView screen)
    {
        string state = LayerPainters.State(session, screen);
        if (!Pictures.TryGetValue(screen, out var recorded) || recorded.State != state)
        {
            var picture = screen.Layers.Count >= 256 && !session.Trying && session.ShownState == "normal" && session.TextEdited is null
                ? RecordDenseLayers(session, screen.Layers)
                : RecordLayers(session, screen.Layers);
            recorded = new Recorded(state, picture);
            Pictures.AddOrUpdate(screen, recorded);
        }
        canvas.DrawPicture(recorded.Picture);
    }

    private static SKPicture RecordDenseLayers(EditorSession session, IReadOnlyList<LayerView> layers)
    {
        const int blockSize = 32;
        using var recorder = new SKPictureRecorder();
        var target = recorder.BeginRecording(SKRect.Create(0, 0, session.Size.Width, session.Size.Height));
        for (int start = 0; start < layers.Count; start += blockSize)
        {
            int count = Math.Min(blockSize, layers.Count - start);
            var first = layers[start];
            bool same = Blocks.TryGetValue(first, out var block) && block.Size == session.Size && block.Layers.Length == count;
            if (same)
                for (int i = 0; i < count; i++)
                    if (!ReferenceEquals(block!.Layers[i], layers[start + i])) { same = false; break; }
            if (!same)
            {
                var part = new LayerView[count];
                for (int i = 0; i < count; i++) part[i] = layers[start + i];
                block = new LayerBlock(session.Size, part, RecordLayers(session, part));
                Blocks.AddOrUpdate(first, block);
            }
            target.DrawPicture(block!.Picture);
        }
        return recorder.EndRecording();

    }

    private static SKPicture RecordLayers(EditorSession session, IEnumerable<LayerView> layers, SKRect? bounds = null)
    {
        using var recorder = new SKPictureRecorder();
        var target = recorder.BeginRecording(bounds ?? SKRect.Create(0, 0, session.Size.Width, session.Size.Height));
        foreach (var layer in layers) LayerPainters.Draw(target, session, layer);
        return recorder.EndRecording();
    }

    // The screen's name above it (stage.js drawName: 600, 12.5 px; the picked one brighter).
    private static void DrawName(SKCanvas canvas, ScreenView screen, float x, float y, float width, bool active)
    {
        var font = Font("Segoe UI", true, 12.5f, subpixel: false);
        using var paint = new SKPaint { Color = active ? Palette.NameActive : Palette.NameOther, IsAntialias = true };
        string name = screen.Kind switch { ScreenKind.Popup => $"{screen.Name} · popup", ScreenKind.Special => screen.Name, _ => screen.Name };
        if (font.MeasureText(name) > width)
        {
            float room = width - font.MeasureText("…");
            name = room > 0 ? name[..font.BreakText(name, room)].TrimEnd(' ', '·') + "…" : "";
        }
        canvas.DrawText(name, x, y, SKTextAlign.Center, font, paint);
    }

    internal static SKRect? LayerRect(EditorSession session, Camera camera, IReadOnlyList<Placed> placed, string key,
        DragPreview? drag = null)
    {
        var owner = session.OwnerOf(key);
        bool moves = drag?.Moves(key) == true;
        var p = placed.FirstOrDefault(item => item.Screen.Key == (moves ? drag!.Target.Key : owner?.Key));
        if (p is null || owner?.Layers.FirstOrDefault(item => item.Key == key) is not { } layer) return null;
        return ToView(camera, p, moves && ReferenceEquals(drag!.Screen, owner) ? drag.RectOf(layer) : layer.Rect);
    }

    internal static SKRect ToView(Camera camera, Placed page, PixelRect rect)
    {
        var a = camera.ToView(page.X + rect.X, page.Y + rect.Y);
        var b = camera.ToView(page.X + rect.Right, page.Y + rect.Bottom);
        return new SKRect(a.X, a.Y, b.X, b.Y);
    }

    // Several selected layers: a thin frame on each and one around them all, as Figma. Its corners stretch them together.
    private static void GroupFrame(SKCanvas canvas, EditorSession session, Camera camera, IReadOnlyList<Placed> placed, DragPreview? drag, SKPoint? pointer)
    {
        var layers = session.SelectedLayers;
        if (PageOfSelection(session, placed, drag) is not { } p || SelectionRect(session, camera, placed, drag) is not { } frame) return;
        using var thin = new SKPaint { Color = Palette.Frame, IsStroke = true, IsAntialias = true };
        foreach (var layer in layers) Outline(canvas, ToView(camera, p, drag?.RectOf(layer) ?? layer.Rect), ThinLine, thin);
        Outline(canvas, frame, FrameLine);
        if (session.KeyObject is { } key && LayerRect(session, camera, placed, key, drag) is { } own) Outline(canvas, own, KeyLine);
        if (!session.CanEdit || session.SelectionLocked) return;
        if (session.Marked.Count == 0) FramePoints.Draw(canvas, frame, camera.Scale, pointer);
        // Only the marked ones can be stretched now (05-106)
        else foreach (var one in SmartHandles.MarkedFrames(session, drag?.Rects()))
            FramePoints.Draw(canvas, ToView(camera, p, one), camera.Scale, pointer);
    }

    private static Placed? PageOfSelection(EditorSession session, IReadOnlyList<Placed> placed, DragPreview? drag)
    {
        string? page = session.Selection is { } key ? drag?.Target.Key ?? session.OwnerOf(key)?.Key : null;
        return placed.FirstOrDefault(item => item.Screen.Key == page);
    }

    // The common frame of what is selected, in view pixels
    internal static SKRect? SelectionRect(EditorSession session, Camera camera, IReadOnlyList<Placed> placed, DragPreview? drag = null) =>
        PageOfSelection(session, placed, drag) is { } p && session.SelectionBounds is { } bounds ? ToView(camera, p, drag?.Rect ?? bounds) : null;

    // The selected layer: a frame and, in Design, white corners; hover: a thin frame, as in Figma.
    internal static void Frame(SKCanvas canvas, EditorSession session, Camera camera, IReadOnlyList<Placed> placed,
        string key, float width, bool corners, DragPreview? drag = null, SKPoint? pointer = null)
    {
        if (LayerRect(session, camera, placed, key, drag) is not { } r) return;
        Outline(canvas, r, width);
        if (corners) FramePoints.Draw(canvas, r, camera.Scale, pointer);
    }

    // The lines of the frames in view pixels. The thin one stays a single pixel of the screen up to 150 %.
    // The thick one is the key object's (05-136).
    public const float FrameLine = 1.5f, ThinLine = .9f, KeyLine = 3;

    // One line that covers whole pixels of the screen: between them it would blur into two pale ones
    public static void Outline(SKCanvas canvas, SKRect rect, float width)
    {
        using var line = new SKPaint { Color = Palette.Frame, IsStroke = true, IsAntialias = true };
        Outline(canvas, rect, width, line);
    }

    private static void Outline(SKCanvas canvas, SKRect rect, float width, SKPaint line)
    {
        var matrix = canvas.TotalMatrix;
        float scale = matrix.ScaleX, pixels = Math.Max(1, MathF.Round(width * scale, MidpointRounding.AwayFromZero));
        float half = pixels % 2 / 2;
        float X(float x) => (MathF.Round(x * scale + matrix.TransX - half) + half - matrix.TransX) / scale;
        float Y(float y) => (MathF.Round(y * scale + matrix.TransY - half) + half - matrix.TransY) / scale;
        line.StrokeWidth = pixels / scale;
        canvas.DrawRect(new SKRect(X(rect.Left), Y(rect.Top), X(rect.Right), Y(rect.Bottom)), line);
    }

    // One pixel wider than the line on each side
    internal static SKPaint? HaloUnder(SKPaint line) => Palette.Halo.Alpha == 0 ? null
        : new SKPaint { Color = Palette.Halo, IsStroke = true, StrokeWidth = line.StrokeWidth + 2, IsAntialias = true };

    // Looking a family up in the system's fonts is the slow part of text; each typeface and font is made once.
    // Kept for the process: a project uses a handful of families and sizes.
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<(string, bool, float, bool), SKFont> Fonts = new();

    internal static SKFont Font(string family, bool bold, float size, bool subpixel) =>
        Fonts.GetOrAdd((family, bold, size, subpixel), key =>
            new SKFont(SKTypeface.FromFamilyName(key.Item1, key.Item2 ? SKFontStyle.Bold : SKFontStyle.Normal), key.Item3)
            { Edging = SKFontEdging.Antialias, Subpixel = key.Item4 });

    internal static SKRect Inflate(SKRect r, float d) => new(r.Left - d, r.Top - d, r.Right + d, r.Bottom + d);

    // "#RRGGBB" or "#AARRGGBB", as the document stores them.
    public static SKColor? ParseColor(string? value) => value is not null && SKColor.TryParse(value, out var color) ? color : null;
}

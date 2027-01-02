using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// The words of a layer for the field they are typed in (05-118), so that they stay where they are drawn. In pixels of the
// panel; Baseline is measured from the top of the layer. Align: left, center or right.
public sealed class TextPlace(SKFont font, SKColor color, string align, float baseline)
{
    public const float Pad = 4;  // between the words and the side of the layer they stand at

    // The font that is there, which may not be the one the project names
    public string Family => font.Typeface.FamilyName;
    public bool Bold => font.Typeface.IsBold;
    public float Size => font.Size;
    public SKColor Color => color;
    public string Align => align;
    public float Baseline => baseline;
    public float Width(string text) => font.MeasureText(text);
}

// How each control kind of Core's ControlCatalog looks, one painter per kind (05-008, step 8). A layer of another kind
// is drawn as a dashed frame: the document keeps it, the editor cannot show it.
public static class LayerPainters
{
    // Live: what Try or the state shown in Design changes in the look, as text. A screen's recorded picture is drawn again when it differs.
    private sealed record Painter(Action<SKCanvas, EditorSession, LayerView, SKRect> Draw, Func<EditorSession, LayerView, string>? Live = null);

    private static readonly Dictionary<string, Painter> Kinds = new(StringComparer.Ordinal)
    {
        ["button"] = new(Button, (session, layer) => (session.StateOf(layer.Key) is var role && role != "normal" ? $"{layer.Key}!{role};" : "") + Typed(session, layer)),
        ["label"] = new(Label, Typed),
        ["shape"] = new(Shape),
        ["slider"] = new(Slider, (session, layer) => $"{layer.Key}={session.SliderValue(layer.Key):R};")
    };

    // Its words are being typed: the field with them stands in their place (05-118)
    private static string Typed(EditorSession session, LayerView layer) => session.TextEdited == layer.Key ? $"{layer.Key}|;" : "";

    public static bool Knows(string kind) => Kinds.ContainsKey(kind);

    internal static void Draw(SKCanvas canvas, EditorSession session, LayerView layer, PixelRect? preview = null)
    {
        if (layer.Hidden) return;
        var rect = Place(preview ?? layer.Rect);
        if (Kinds.TryGetValue(layer.Kind, out var painter)) painter.Draw(canvas, session, layer, rect);
        else Unknown(canvas, rect);
    }

    internal static SKRect Place(PixelRect rect) => SKRect.Create((float)rect.X, (float)rect.Y, (float)rect.Width, (float)rect.Height);

    // The lines of a layer in the outline view, the ones the painters below fill. bounds: its place as well, where its form
    // is another one. A label is its text; without one its place is all there is to see.
    internal static IEnumerable<Contour> Contours(EditorSession session, LayerView layer, PixelRect at, bool bounds)
    {
        var rect = Place(at);
        var native = layer.ReadData["native"] as JsonObject;
        switch (layer.Kind)
        {
            case "button":
                yield return new(rect, Number(native?["radius"]));
                yield break;
            case "label":
                if (bounds || TextOf(session, layer) is null) yield return new(rect, Soft: true);
                yield break;
            case "shape":
                bool ellipse = Text(native?["shape"]) == "ellipse";
                float radius = Number(native?["radius"]), thickness = Number(native?["thickness"]);
                yield return new(rect, radius, ellipse);
                if (thickness > 0 && 2 * thickness < Math.Min(rect.Width, rect.Height) && Color(native?["strokeColor"]) is { Alpha: > 0 })
                    yield return new(CanvasRenderer.Inflate(rect, -thickness), Math.Max(0, radius - thickness / 2), ellipse, Soft: true);
                if (bounds && ellipse) yield return new(rect, Soft: true);
                yield break;
            case "slider":
                var parts = PartsOf(session, layer, rect);
                yield return new(parts.Bar, parts.Radius);
                yield return new(parts.Thumb, Ellipse: parts.Round);
                if (bounds) yield return new(rect, Soft: true);
                yield break;
            default:
                yield return new(rect);
                yield break;
        }
    }

    // The text a layer is drawn with
    internal static TextInk? TextOf(EditorSession session, LayerView layer) => session.TextEdited == layer.Key ? null : layer.Kind switch
    {
        "button" => InkOfButton(session, layer).Text, "label" => InkOfLabel(layer).Text, _ => null
    };

    // Where the words of a layer stand and what they are drawn with, whether it has any now or not; null for a kind without them
    public static TextPlace? PlaceOf(EditorSession session, LayerView layer)
    {
        var data = layer.ReadData;
        var from = layer.Kind switch { "label" => data, "button" => (data["states"]?[session.StateOf(layer.Key)] ?? data["states"]?["normal"]) as JsonObject, _ => null };
        if (from is null) return null;
        var parts = (Text(from["textAlign"]) ?? (layer.Kind == "button" ? "middle-center" : "middle-left")).Split('-');
        var font = TextInk.FontOf(data["font"]);
        return new(font, Color(from["textColor"]) ?? SKColors.Black, parts.Length > 1 ? parts[1] : "left",
            TextInk.Baseline(parts[0], Place(layer.Rect with { X = 0, Y = 0 }), font.Metrics.Ascent, font.Metrics.Descent));
    }

    // What of the session the layers' look depends on besides the ScreenView itself.
    internal static string State(EditorSession session, ScreenView screen)
    {
        if (!session.Trying && session.ShownState == "normal" && session.TextEdited is null) return "";
        var state = new System.Text.StringBuilder();
        foreach (var layer in screen.Layers)
            if (Kinds.TryGetValue(layer.Kind, out var painter) && painter.Live is { } live) state.Append(live(session, layer));
        return state.ToString();
    }

    // What a painter took from the layer's record, kept while only its place changes (Appearance): moving a group records
    // its picture anew at each step, and most of that was reading the JSON and laying out the same words.
    private sealed record ButtonInk(string Role, SKColor Fill, float Radius, TextInk? Text);
    private sealed record LabelInk(TextInk? Text);

    private static ButtonInk InkOfButton(EditorSession session, LayerView layer)
    {
        string role = session.StateOf(layer.Key);
        if (layer.Look.Drawn is not ButtonInk ink || ink.Role != role)
        {
            var data = layer.ReadData;
            var state = data["states"]?[role] ?? data["states"]?["normal"];
            layer.Look.Drawn = ink = new(role, Color(state?["fill"]) ?? SKColors.Gray, Number((data["native"] as JsonObject)?["radius"]),
                TextInk.Of(Text(state?["text"]), Color(state?["textColor"]), Text(state?["textAlign"]) ?? "middle-center", data["font"]));
        }
        return ink;
    }

    private static LabelInk InkOfLabel(LayerView layer)
    {
        if (layer.Look.Drawn is not LabelInk ink)
            layer.Look.Drawn = ink = new(TextInk.Of(Text(layer.ReadData["text"]), Color(layer.ReadData["textColor"]), Text(layer.ReadData["textAlign"]), layer.ReadData["font"]));
        return ink;
    }

    private static void Button(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        var ink = InkOfButton(session, layer);
        using var paint = new SKPaint { Color = ink.Fill, IsAntialias = true };
        canvas.DrawRoundRect(rect, ink.Radius, ink.Radius, paint);
        TextOf(session, layer)?.Draw(canvas, rect);
    }

    private static void Label(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect) => TextOf(session, layer)?.Draw(canvas, rect);

    private sealed record ShapeInk(float Radius, bool Ellipse, SKColor Fill, float Thickness, SKColor? Stroke);

    private static void Shape(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        if (layer.Look.Drawn is not ShapeInk ink)
        {
            var native = layer.ReadData["native"] as JsonObject;
            layer.Look.Drawn = ink = new ShapeInk(Number(native?["radius"]), native?["shape"]?.GetValue<string>() == "ellipse",
                Color(layer.ReadData["fillColor"]) ?? SKColors.Gray, Number(native?["thickness"]), Color(native?["strokeColor"]));
        }
        using var paint = new SKPaint { Color = ink.Fill, IsAntialias = true };
        if (ink.Ellipse) canvas.DrawOval(rect, paint); else canvas.DrawRoundRect(rect, ink.Radius, ink.Radius, paint);
        if (ink.Thickness > 0 && ink.Stroke is { Alpha: > 0 } stroke)
        {
            paint.Color = stroke;
            paint.IsStroke = true;
            paint.StrokeWidth = ink.Thickness;
            var inner = CanvasRenderer.Inflate(rect, -ink.Thickness / 2);
            if (ink.Ellipse) canvas.DrawOval(inner, paint); else canvas.DrawRoundRect(inner, ink.Radius, ink.Radius, paint);
        }
    }

    private readonly record struct SliderParts(SKRect Bar, SKRect Filled, SKRect Thumb, float Radius, bool Round);

    private sealed record SliderInk(string Orientation, float Track, float Radius, float ThumbWidth, float ThumbHeight, bool Round,
        SKColor Back, SKColor Fill, SKColor Knob);

    private static SliderInk InkOfSlider(LayerView layer)
    {
        if (layer.Look.Drawn is not SliderInk ink)
        {
            var native = layer.ReadData["native"] as JsonObject;
            float track = Number(native?["trackWidth"], 12);
            layer.Look.Drawn = ink = new SliderInk(Text(layer.ReadData["orientation"]) ?? "left-to-right", track,
                Number(native?["radius"], track / 2), Number(native?["thumbWidth"], 26), Number(native?["thumbHeight"], 26),
                Text(native?["thumbType"]) == "ellipse", Color(native?["trackColor"]) ?? SKColors.DimGray,
                Color(layer.ReadData["fillColor"]) ?? Palette.Level, Color(native?["thumbColor"]) ?? SKColors.White);
        }
        return ink;
    }

    private static SliderParts PartsOf(EditorSession session, LayerView layer, SKRect rect)
    {
        var ink = InkOfSlider(layer);
        string orientation = ink.Orientation;
        bool vertical = orientation is "bottom-to-top" or "top-to-bottom";
        double t = session.SliderValue(layer.Key);
        float track = ink.Track, radius = ink.Radius;
        float tw = ink.ThumbWidth, th = ink.ThumbHeight;
        var bar = vertical
            ? SKRect.Create(rect.MidX - track / 2, rect.Top, track, rect.Height)
            : SKRect.Create(rect.Left, rect.MidY - track / 2, rect.Width, track);
        float at = vertical
            ? (float)(orientation == "top-to-bottom" ? rect.Top + t * rect.Height : rect.Bottom - t * rect.Height)
            : (float)(orientation == "right-to-left" ? rect.Right - t * rect.Width : rect.Left + t * rect.Width);
        var filled = vertical
            ? (orientation == "top-to-bottom" ? new SKRect(bar.Left, bar.Top, bar.Right, at) : new SKRect(bar.Left, at, bar.Right, bar.Bottom))
            : (orientation == "right-to-left" ? new SKRect(at, bar.Top, bar.Right, bar.Bottom) : new SKRect(bar.Left, bar.Top, at, bar.Bottom));
        var thumb = vertical ? SKRect.Create(rect.MidX - tw / 2, at - th / 2, tw, th) : SKRect.Create(at - tw / 2, rect.MidY - th / 2, tw, th);
        return new(bar, filled, thumb, radius, ink.Round);
    }

    // GUI Designer's slider: a track, the filled part up to the value and the thumb (E-030 defaults in the sample).
    private static void Slider(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        var ink = InkOfSlider(layer);
        var (bar, filled, thumb, radius, round) = PartsOf(session, layer, rect);
        using var paint = new SKPaint { Color = ink.Back, IsAntialias = true };
        canvas.DrawRoundRect(bar, radius, radius, paint);
        paint.Color = ink.Fill;
        canvas.DrawRoundRect(filled, radius, radius, paint);
        paint.Color = ink.Knob;
        if (round) canvas.DrawOval(thumb, paint); else canvas.DrawRect(thumb, paint);
    }

    private static void Unknown(SKCanvas canvas, SKRect rect)
    {
        using var line = new SKPaint { Color = Palette.Unknown, IsStroke = true, StrokeWidth = 1, PathEffect = SKPathEffect.CreateDash([4, 3], 0) };
        canvas.DrawRect(rect, line);
    }

    // A text ready to be drawn anywhere: its glyphs, its width and where it stands in the layer. Draws as
    // SKCanvas.DrawText with an alignment does, which lays the same text out and measures it each time.
    internal sealed class TextInk
    {
        private readonly SKTextBlob glyphs;
        private readonly SKColor color;
        private readonly string vertical;
        private readonly SKTextAlign align;
        private readonly float width, ascent, descent, size;

        private TextInk(SKTextBlob glyphs, SKFont font, string text, SKColor color, string align)
        {
            (this.glyphs, this.color) = (glyphs, color);
            var parts = align.Split('-');
            vertical = parts[0];
            this.align = (parts.Length > 1 ? parts[1] : "left") switch { "center" => SKTextAlign.Center, "right" => SKTextAlign.Right, _ => SKTextAlign.Left };
            width = this.align == SKTextAlign.Left ? 0 : font.MeasureText(text);
            (ascent, descent, size) = (font.Metrics.Ascent, font.Metrics.Descent, font.Size);
        }

        public static SKFont FontOf(JsonNode? font) =>
            CanvasRenderer.Font(Text(font?["family"]) ?? "Arial", font?["bold"]?.GetValue<bool>() == true, Number(font?["size"], 14), subpixel: true);

        public static TextInk? Of(string? text, SKColor? color, string? align, JsonNode? font)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var skFont = FontOf(font);
            return SKTextBlob.Create(text, skFont) is { } glyphs ? new(glyphs, skFont, text, color ?? SKColors.Black, align ?? "middle-left") : null;
        }

        public void Draw(SKCanvas canvas, SKRect rect)
        {
            using var paint = new SKPaint { Color = color, IsAntialias = true };
            Draw(canvas, rect, paint);
        }

        // Letters lower than this on the screen would run together as contours and are filled, as Illustrator does with all
        private const float Readable = 22;

        // line: its width is in pixels of the screen
        public void DrawContour(SKCanvas canvas, SKRect rect, SKPaint line)
        {
            float scale = canvas.TotalMatrix.ScaleX;
            using var paint = new SKPaint { Color = line.Color, IsAntialias = true, IsStroke = size * scale >= Readable * line.StrokeWidth, StrokeWidth = line.StrokeWidth / scale };
            Draw(canvas, rect, paint);
        }

        private void Draw(SKCanvas canvas, SKRect rect, SKPaint paint)
        {
            float x = align switch
            {
                SKTextAlign.Center => rect.MidX - width * 0.5f,
                SKTextAlign.Right => rect.Right - TextPlace.Pad - width,
                _ => rect.Left + TextPlace.Pad
            };
            canvas.DrawText(glyphs, x, Baseline(vertical, rect, ascent, descent), paint);
        }

        internal static float Baseline(string vertical, SKRect rect, float ascent, float descent) => vertical switch
        {
            "top" => rect.Top + TextPlace.Pad - ascent,
            "bottom" => rect.Bottom - TextPlace.Pad - descent,
            _ => rect.MidY - (ascent + descent) / 2
        };
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static float Number(JsonNode? node, float fallback = 0) => (float)(LayerView.Number(node) ?? fallback);

    private static SKColor? Color(JsonNode? node) => CanvasRenderer.ParseColor(Text(node));
}

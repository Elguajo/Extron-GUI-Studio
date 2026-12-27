using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using SkiaSharp;

namespace Editor.Canvas;

// How each control kind of Core's ControlCatalog looks, one painter per kind (05-008, step 8). A layer of another kind
// is drawn as a dashed frame: the document keeps it, the editor cannot show it.
public static class LayerPainters
{
    // Live: what Try or the state shown in Design changes in the look, as text. A screen's recorded picture is drawn again when it differs.
    private sealed record Painter(Action<SKCanvas, EditorSession, LayerView, SKRect> Draw, Func<EditorSession, LayerView, string>? Live = null);

    private static readonly Dictionary<string, Painter> Kinds = new(StringComparer.Ordinal)
    {
        ["button"] = new(Button, (session, layer) => session.StateOf(layer.Key) is var role && role != "normal" ? $"{layer.Key}!{role};" : ""),
        ["label"] = new(Label),
        ["shape"] = new(Shape),
        ["slider"] = new(Slider, (session, layer) => $"{layer.Key}={session.SliderValue(layer.Key):R};")
    };

    public static bool Knows(string kind) => Kinds.ContainsKey(kind);

    internal static void Draw(SKCanvas canvas, EditorSession session, LayerView layer, PixelRect? preview = null)
    {
        if (layer.Hidden) return;
        var geometry = preview ?? layer.Rect;
        var rect = SKRect.Create((float)geometry.X, (float)geometry.Y, (float)geometry.Width, (float)geometry.Height);
        if (Kinds.TryGetValue(layer.Kind, out var painter)) painter.Draw(canvas, session, layer, rect);
        else Unknown(canvas, rect);
    }

    // The form of a layer's edge for the outline view: the radius of its corners, or an ellipse
    internal static (float Radius, bool Ellipse) Corners(LayerView layer) => layer.Kind is "button" or "shape" && layer.ReadData["native"] is JsonObject native
        ? (Number(native["radius"]), layer.Kind == "shape" && Text(native["shape"]) == "ellipse") : default;

    // What of the session the layers' look depends on besides the ScreenView itself.
    internal static string State(EditorSession session, ScreenView screen)
    {
        var state = new System.Text.StringBuilder();
        foreach (var layer in screen.Layers)
            if (Kinds.TryGetValue(layer.Kind, out var painter) && painter.Live is { } live) state.Append(live(session, layer));
        return state.ToString();
    }

    // What a painter took from the layer's record, kept while only its place changes (Appearance): moving a group records
    // its picture anew at each step, and most of that was reading the JSON and laying out the same words.
    private sealed record ButtonInk(string Role, SKColor Fill, float Radius, TextInk? Text);
    private sealed record LabelInk(TextInk? Text);

    private static void Button(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        string role = session.StateOf(layer.Key);
        if (layer.Look.Drawn is not ButtonInk ink || ink.Role != role)
        {
            var data = layer.ReadData;
            var state = data["states"]?[role] ?? data["states"]?["normal"];
            layer.Look.Drawn = ink = new(role, Color(state?["fill"]) ?? SKColors.Gray, Number((data["native"] as JsonObject)?["radius"]),
                TextInk.Of(Text(state?["text"]), Color(state?["textColor"]), Text(state?["textAlign"]) ?? "middle-center", data["font"]));
        }
        using var paint = new SKPaint { Color = ink.Fill, IsAntialias = true };
        canvas.DrawRoundRect(rect, ink.Radius, ink.Radius, paint);
        ink.Text?.Draw(canvas, rect);
    }

    private static void Label(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        if (layer.Look.Drawn is not LabelInk ink)
            layer.Look.Drawn = ink = new(TextInk.Of(Text(layer.ReadData["text"]), Color(layer.ReadData["textColor"]), Text(layer.ReadData["textAlign"]), layer.ReadData["font"]));
        ink.Text?.Draw(canvas, rect);
    }

    private static void Shape(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        var native = layer.ReadData["native"] as JsonObject;
        float radius = Number(native?["radius"]);
        bool ellipse = native?["shape"]?.GetValue<string>() == "ellipse";
        using var paint = new SKPaint { Color = Color(layer.ReadData["fillColor"]) ?? SKColors.Gray, IsAntialias = true };
        if (ellipse) canvas.DrawOval(rect, paint); else canvas.DrawRoundRect(rect, radius, radius, paint);
        float thickness = Number(native?["thickness"]);
        if (thickness > 0 && Color(native?["strokeColor"]) is { Alpha: > 0 } stroke)
        {
            using var line = new SKPaint { Color = stroke, IsStroke = true, StrokeWidth = thickness, IsAntialias = true };
            var inner = CanvasRenderer.Inflate(rect, -thickness / 2);
            if (ellipse) canvas.DrawOval(inner, line); else canvas.DrawRoundRect(inner, radius, radius, line);
        }
    }

    // GUI Designer's slider: a track, the filled part up to the value and the thumb (E-030 defaults in the sample).
    private static void Slider(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        var native = layer.ReadData["native"] as JsonObject;
        string orientation = Text(layer.ReadData["orientation"]) ?? "left-to-right";
        bool vertical = orientation is "bottom-to-top" or "top-to-bottom";
        double t = session.SliderValue(layer.Key);
        float track = Number(native?["trackWidth"], 12), radius = Number(native?["radius"], track / 2);
        float tw = Number(native?["thumbWidth"], 26), th = Number(native?["thumbHeight"], 26);
        var bar = vertical
            ? SKRect.Create(rect.MidX - track / 2, rect.Top, track, rect.Height)
            : SKRect.Create(rect.Left, rect.MidY - track / 2, rect.Width, track);
        using var back = new SKPaint { Color = Color(native?["trackColor"]) ?? SKColors.DimGray, IsAntialias = true };
        canvas.DrawRoundRect(bar, radius, radius, back);
        float at = vertical
            ? (float)(orientation == "top-to-bottom" ? rect.Top + t * rect.Height : rect.Bottom - t * rect.Height)
            : (float)(orientation == "right-to-left" ? rect.Right - t * rect.Width : rect.Left + t * rect.Width);
        var filled = vertical
            ? (orientation == "top-to-bottom" ? new SKRect(bar.Left, bar.Top, bar.Right, at) : new SKRect(bar.Left, at, bar.Right, bar.Bottom))
            : (orientation == "right-to-left" ? new SKRect(at, bar.Top, bar.Right, bar.Bottom) : new SKRect(bar.Left, bar.Top, at, bar.Bottom));
        using var fill = new SKPaint { Color = Color(layer.ReadData["fillColor"]) ?? Palette.Level, IsAntialias = true };
        canvas.DrawRoundRect(filled, radius, radius, fill);
        var thumb = vertical ? SKRect.Create(rect.MidX - tw / 2, at - th / 2, tw, th) : SKRect.Create(at - tw / 2, rect.MidY - th / 2, tw, th);
        using var knob = new SKPaint { Color = Color(native?["thumbColor"]) ?? SKColors.White, IsAntialias = true };
        if (Text(native?["thumbType"]) == "ellipse") canvas.DrawOval(thumb, knob); else canvas.DrawRect(thumb, knob);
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
        private readonly float width, ascent, descent;

        private TextInk(SKTextBlob glyphs, SKFont font, string text, SKColor color, string align)
        {
            (this.glyphs, this.color) = (glyphs, color);
            var parts = align.Split('-');
            vertical = parts[0];
            this.align = (parts.Length > 1 ? parts[1] : "left") switch { "center" => SKTextAlign.Center, "right" => SKTextAlign.Right, _ => SKTextAlign.Left };
            width = this.align == SKTextAlign.Left ? 0 : font.MeasureText(text);
            (ascent, descent) = (font.Metrics.Ascent, font.Metrics.Descent);
        }

        public static TextInk? Of(string? text, SKColor? color, string? align, JsonNode? font)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var skFont = CanvasRenderer.Font(Text(font?["family"]) ?? "Arial", font?["bold"]?.GetValue<bool>() == true, Number(font?["size"], 14), subpixel: true);
            return SKTextBlob.Create(text, skFont) is { } glyphs ? new(glyphs, skFont, text, color ?? SKColors.Black, align ?? "middle-left") : null;
        }

        public void Draw(SKCanvas canvas, SKRect rect)
        {
            const float pad = 4;
            float x = align switch
            {
                SKTextAlign.Center => rect.MidX - width * 0.5f,
                SKTextAlign.Right => rect.Right - pad - width,
                _ => rect.Left + pad
            };
            float y = vertical switch
            {
                "top" => rect.Top + pad - ascent,
                "bottom" => rect.Bottom - pad - descent,
                _ => rect.MidY - (ascent + descent) / 2
            };
            using var paint = new SKPaint { Color = color, IsAntialias = true };
            canvas.DrawText(glyphs, x, y, paint);
        }
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static float Number(JsonNode? node, float fallback = 0) => (float)(LayerView.Number(node) ?? fallback);

    private static SKColor? Color(JsonNode? node) => CanvasRenderer.ParseColor(Text(node));
}

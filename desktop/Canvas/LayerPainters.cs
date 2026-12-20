using System.Text.Json.Nodes;
using Extron.Studio.Core;
using SkiaSharp;

namespace Extron.Studio.Canvas;

// How each control kind of Core's ControlCatalog looks, one painter per kind (05-008, step 8). A layer of another kind
// is drawn as a dashed frame: the document keeps it, Studio cannot show it.
public static class LayerPainters
{
    // Live: what Try changes in the look, as text. A screen's recorded picture is drawn again when it differs.
    private sealed record Painter(Action<SKCanvas, EditorSession, LayerView, SKRect> Draw, Func<EditorSession, LayerView, string>? Live = null);

    private static readonly Dictionary<string, Painter> Kinds = new(StringComparer.Ordinal)
    {
        ["button"] = new(Button, (session, layer) => Held(session, layer) ? $"{layer.Key}!;" : ""),
        ["label"] = new(Label),
        ["shape"] = new(Shape),
        ["slider"] = new(Slider, (session, layer) => $"{layer.Key}={session.SliderValue(layer.Key):R};")
    };

    public static bool Knows(string kind) => Kinds.ContainsKey(kind);

    internal static void Draw(SKCanvas canvas, EditorSession session, LayerView layer, PixelRect? preview = null)
    {
        var geometry = preview ?? layer.Rect;
        var rect = SKRect.Create(geometry.X, geometry.Y, geometry.Width, geometry.Height);
        if (Kinds.TryGetValue(layer.Kind, out var painter)) painter.Draw(canvas, session, layer, rect);
        else Unknown(canvas, rect);
    }

    // What of the session the layers' look depends on besides the ScreenView itself.
    internal static string State(EditorSession session, ScreenView screen)
    {
        string state = "";
        foreach (var layer in screen.Layers)
            if (Kinds.TryGetValue(layer.Kind, out var painter) && painter.Live is { } live) state += live(session, layer);
        return state;
    }

    private static bool Held(EditorSession session, LayerView layer) => session.Trying && session.Pressed == layer.Key;

    private static void Button(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        var data = layer.Data;
        string role = Held(session, layer) ? "pressed" : "normal";
        var state = data["states"]?[role] ?? data["states"]?["normal"];
        float radius = Number((data["native"] as JsonObject)?["radius"]);
        using var paint = new SKPaint { Color = Color(state?["fill"]) ?? SKColors.Gray, IsAntialias = true };
        canvas.DrawRoundRect(rect, radius, radius, paint);
        DrawText(canvas, rect, Text(state?["text"]), Color(state?["textColor"]), Text(state?["textAlign"]) ?? "middle-center", data["font"]);
    }

    private static void Label(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect) =>
        DrawText(canvas, rect, Text(layer.Data["text"]), Color(layer.Data["textColor"]), Text(layer.Data["textAlign"]), layer.Data["font"]);

    private static void Shape(SKCanvas canvas, EditorSession session, LayerView layer, SKRect rect)
    {
        var native = layer.Data["native"] as JsonObject;
        float radius = Number(native?["radius"]);
        bool ellipse = native?["shape"]?.GetValue<string>() == "ellipse";
        using var paint = new SKPaint { Color = Color(layer.Data["fillColor"]) ?? SKColors.Gray, IsAntialias = true };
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
        var native = layer.Data["native"] as JsonObject;
        string orientation = Text(layer.Data["orientation"]) ?? "left-to-right";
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
        using var fill = new SKPaint { Color = Color(layer.Data["fillColor"]) ?? Palette.Accent, IsAntialias = true };
        canvas.DrawRoundRect(filled, radius, radius, fill);
        var thumb = vertical ? SKRect.Create(rect.MidX - tw / 2, at - th / 2, tw, th) : SKRect.Create(at - tw / 2, rect.MidY - th / 2, tw, th);
        using var knob = new SKPaint { Color = Color(native?["thumbColor"]) ?? SKColors.White, IsAntialias = true };
        if (Text(native?["thumbType"]) == "ellipse") canvas.DrawOval(thumb, knob); else canvas.DrawRect(thumb, knob);
    }

    private static void Unknown(SKCanvas canvas, SKRect rect)
    {
        using var line = new SKPaint { Color = Palette.NameOther, IsStroke = true, StrokeWidth = 1, PathEffect = SKPathEffect.CreateDash([4, 3], 0) };
        canvas.DrawRect(rect, line);
    }

    private static void DrawText(SKCanvas canvas, SKRect rect, string? text, SKColor? color, string? align, JsonNode? font)
    {
        if (string.IsNullOrEmpty(text)) return;
        string family = Text(font?["family"]) ?? "Arial";
        bool bold = font?["bold"]?.GetValue<bool>() == true;
        var skFont = CanvasRenderer.Font(family, bold, Number(font?["size"], 14), subpixel: true);
        using var paint = new SKPaint { Color = color ?? SKColors.Black, IsAntialias = true };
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

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static float Number(JsonNode? node, float fallback = 0) =>
        node is JsonValue v && v.TryGetValue<double>(out var d) ? (float)d : fallback;

    private static SKColor? Color(JsonNode? node) => CanvasRenderer.ParseColor(Text(node));
}

using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// A quarter turn or a mirror image of what is selected (05-126). Unlike Figma no layer keeps an angle: a control of a touch
// panel has a rect and nothing more. The layers change places as one picture, a slider takes its new direction and the
// words stay level.
public enum LayerTurn { Right, FlipHorizontal, FlipVertical }

public sealed partial class Document
{
    // The layers of one screen turned about the middle of their common frame. What looks the same after it comes back as this
    // document, so the editor adds no undo step.
    public Document TurnLayers(IReadOnlyCollection<string> layerKeys, LayerTurn turn)
    {
        var rects = GroupRects(layerKeys);
        var places = LayerGeometry.Turn([.. rects.Values], turn);
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        bool changed = false;
        foreach (var (index, rect, place) in indexes.Zip(rects.Values, places))
        {
            var layer = owner.Layers[index];
            if (rect == place && !TurnedFields(layer, turn).Any()) continue;
            RequireUnlocked(layer);
            var turned = owner.Edit(index);
            turned["rect"] = Pixels.Write(place);
            foreach (var (of, field, value) in TurnedFields(turned, turn).ToList()) of[field] = value;
            changed = true;
        }
        return changed ? new Document(draft) : this;
    }

    // Clockwise, as a quarter turn to the right takes them
    private static readonly string[] Directions = ["left-to-right", "top-to-bottom", "right-to-left", "bottom-to-top"];

    // What changes in a layer besides its place: a slider's direction and its thumb, the side a text stands at
    internal static IEnumerable<(JsonObject Of, string Field, JsonNode Value)> TurnedFields(JsonObject layer, LayerTurn turn)
    {
        var kind = ControlCatalog.Find(TextOf(layer, "kind"));
        if (kind is { SetsValue: true })
        {
            int at = Array.IndexOf(Directions, TextOf(layer, "orientation") ?? Directions[0]);
            int by = turn == LayerTurn.Right ? 1 : at % 2 == (turn == LayerTurn.FlipHorizontal ? 0 : 1) ? 2 : 0;
            if (at >= 0 && by > 0) yield return (layer, "orientation", Directions[(at + by) % 4]);
            if (turn == LayerTurn.Right && layer["native"] is JsonObject native && native["thumbWidth"] is { } width && native["thumbHeight"] is { } height && !JsonNode.DeepEquals(width, height))
            {
                yield return (native, "thumbWidth", height.DeepClone());
                yield return (native, "thumbHeight", width.DeepClone());
            }
        }
        if (turn == LayerTurn.Right) yield break;
        if ((TextOf(layer, "textAlign") ?? (kind is { IsText: true } ? "middle-left" : null)) is { } own && Mirrored(own, turn) is { } side)
            yield return (layer, "textAlign", side);
        foreach (var (_, node) in layer["states"] as JsonObject ?? [])
            if (node is JsonObject state && TextOf(state, "textAlign") is { } align && Mirrored(align, turn) is { } other)
                yield return (state, "textAlign", other);
    }

    // "middle-left" → "middle-right"; null: the same in the mirror
    private static string? Mirrored(string align, LayerTurn turn) => align.Split('-') is not [var down, var across] ? null : (turn, down, across) switch
    {
        (LayerTurn.FlipHorizontal, _, "left") => $"{down}-right",
        (LayerTurn.FlipHorizontal, _, "right") => $"{down}-left",
        (LayerTurn.FlipVertical, "top", _) => $"bottom-{across}",
        (LayerTurn.FlipVertical, "bottom", _) => $"top-{across}",
        _ => null
    };

    private static string? TextOf(JsonObject node, string field) => node[field] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}

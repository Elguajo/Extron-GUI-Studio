using System.Text.Json.Nodes;
using Editor.Core.Model;

namespace Extron.Studio.Export;

/// <summary>
/// The document as the exports read it: the panel by its key, Object ID and Control ID on the elements, whole pixels,
/// without what only the editor uses. In the project they stand under "integrations" (docs/schema-4.ru.md of the shared core).
/// </summary>
internal static class GdlSource
{
    private const string Integration = "extron";
    private static readonly string[] Numbers = ["objectId", "controlId"];
    // Marks of the work on the canvas. A hidden layer is shown on the panel (the owner's decision of 25.12.2026).
    private static readonly IReadOnlyList<string> Marks = ProjectFormat.Marks;

    /// <summary>A document without a touch panel has no "profile" here.</summary>
    public static JsonObject Of(Document document)
    {
        var data = document.Snapshot();
        data.Remove("canvas");
        data.Remove("profile");
        if (document.Preset is { } preset) data.Insert(0, "profile", preset);
        Rest(data);

        IEnumerable<JsonObject> screens = document.Behavior is null ? [data]
            : [.. data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Select(screen => screen!.AsObject()), .. data["offline"] is JsonObject offline ? [offline] : Array.Empty<JsonObject>()];
        foreach (var screen in screens)
        {
            if (screen["page"] is JsonObject page)
            {
                page.Remove(ProjectFormat.Place);
                Lift(page);
            }
            foreach (var layer in screen["layers"]!.AsArray().OfType<JsonObject>())
            {
                foreach (string mark in Marks) layer.Remove(mark);
                // The version 5 snapshot holds the resolved button like any other control. The panel gets those
                // values, while the references and overrides stay in the editable source project.
                if (document.IsComponentInstance(layer))
                {
                    layer.Remove("component");
                    layer.Remove("overrides");
                }
                Lift(layer);
                if (Fraction(layer) is { } rect) layer["rect"] = Whole(rect);
                layer.TryAdd("controlId", null);  // EXUI/5 and the GDL library expect the field on every layer
            }
        }
        return data;
    }

    /// <summary>The layer's rect when it has a part of a pixel: the project keeps hundredths, a GDL whole pixels.</summary>
    public static PixelRect? Fraction(JsonObject layer)
    {
        if (layer["rect"] is not JsonArray { Count: 4 } rect) return null;
        var sides = new double[4];
        for (int i = 0; i < 4; i++)
        {
            if (rect[i] is not JsonValue side) return null;
            // A side the editor wrote may be an int, which JsonValue does not give as a double
            if (side.TryGetValue(out int whole)) sides[i] = whole;
            else if (!side.TryGetValue(out sides[i])) return null;
        }
        return sides.All(double.IsInteger) ? null : new(sides[0], sides[1], sides[2], sides[3]);
    }

    // The sides are rounded, not the lengths: controls that touch still touch, and a whole width stays as it is
    private static JsonArray Whole(PixelRect rect)
    {
        int left = (int)Pixels.ToWhole(rect.X), top = (int)Pixels.ToWhole(rect.Y);
        return new(left, top, (int)Pixels.ToWhole(rect.Right) - left, (int)Pixels.ToWhole(rect.Bottom) - top);
    }

    private static void Lift(JsonObject element)
    {
        if ((element["integrations"] as JsonObject)?[Integration] is JsonObject own && own["ids"] is JsonObject ids)
        {
            foreach (string number in Numbers)
                if (ids[number] is { } id) { element[number] = id.DeepClone(); ids.Remove(number); }
            if (ids.Count == 0) own.Remove("ids");
        }
        Rest(element);
    }

    // What is left of Extron's own data stays, so that an export which does not know it says so instead of dropping it
    private static void Rest(JsonObject element)
    {
        if (element["integrations"] is not JsonObject all) return;
        foreach (string other in all.Select(one => one.Key).Where(name => name != Integration || all[name] is JsonObject { Count: 0 }).ToList()) all.Remove(other);
        if (all.Count == 0) element.Remove("integrations");
    }
}

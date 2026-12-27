using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// Projects of Extron GUI Studio up to 0.4.2, the editor this one comes from: versions 1 to 3 under a schema of its own.
// They named touch panels the core does not have, and every element had numbers without the project saying so.
internal static class EarlierStudio
{
    public const int Latest = 3;

    private static readonly Dictionary<string, CanvasSize> Panels = new(StringComparer.Ordinal)
    {
        ["tlp-pro-1025m"] = new(1280, 800), ["tlp-pro-300m-portrait"] = new(320, 480)
    };

    private static readonly NumberRule[] Numbers =
        [new(Integrations.Earlier, "objectId", ["page", "layer"]), new(Integrations.Earlier, "controlId", ["button", "slider"])];

    // The first one had no envelope to tell whose it is
    public static bool Is(JsonObject project) => Panel(project) is not null;

    private static string? Panel(JsonObject project) =>
        project["profile"] is JsonValue value && value.TryGetValue(out string? panel) && Panels.ContainsKey(panel) ? panel : null;

    // After the conversion to version 4
    public static void Convert(JsonObject project)
    {
        if (Panel(project) is { } panel)
        {
            project.Remove("profile");
            project.Insert(0, "canvas", new JsonObject { ["width"] = Panels[panel].Width, ["height"] = Panels[panel].Height, ["preset"] = panel });
        }
        Integrations.AddRules(project, Numbers);
    }
}

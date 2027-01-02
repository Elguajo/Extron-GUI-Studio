using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// What an integration may count on in a project's JSON (docs/architecture.ru.md): all it needs besides Document and
// ProjectFile. The rules themselves stay inside the core.
public static class ProjectFormat
{
    // The marks of the work on the canvas: nothing of them is for a device
    public static IReadOnlyList<string> Marks { get; } = [DocumentRules.Locked, DocumentRules.Hidden, DocumentRules.Group, DocumentRules.GroupName];

    // Where a screen stands on the canvas, on its page
    public const string Place = DocumentRules.Place;

    public static bool IsKey(string? text) => DocumentRules.IsKey(text);

    // A size a canvas can have, or InvalidDataException
    public static CanvasSize Canvas(JsonNode? size) => DocumentRules.Canvas(size);

    // The links of a project with pages, popups and links, and what is wrong with them
    public static BehaviorGraph Links(JsonObject project) => new(project);

    // UTF-8, one value on a line, stable for Git: the text of a project file
    public static byte[] Write(JsonNode project) => ProjectText.Format(project);
}

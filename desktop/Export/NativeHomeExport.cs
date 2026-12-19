using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Generation;

namespace Extron.Studio.Export;

public sealed record NativeExportResult(string Path, Guid ProjectId, string Sha256);

/// <summary>
/// The independent GDL path of 04-015: StudioDocument → HomeSpec → HomeGenerator.CreateFile, with no ExporterKit,
/// GUI Designer, donor or external process. Scope is the generator's: one Home page on TLP Pro 1025M with a shape,
/// a label, a button and a slider in this order. Not wired to the Export button until stage 05.
/// HomeSpec skips JSON members it does not know, so every member is checked here first: a value the generator
/// would drop or replace is refused instead of being lost silently.
/// </summary>
public static class NativeHomeExport
{
    public const string Profile = "tlp-pro-1025m";
    const int Width = 1280, Height = 800;
    static readonly string[] Kinds = ["shape", "label", "button", "slider"];
    static readonly string[] Common = ["key", "kind", "name", "objectId", "controlId", "rect"];
    static readonly Dictionary<string, string[]> Members = new()
    {
        ["shape"] = ["fillColor", "native"],
        ["label"] = ["text", "textColor", "textAlign", "font"],
        ["button"] = ["font", "states"],
        ["slider"] = ["orientation", "min", "max", "fillColor", "native"],
    };
    static readonly Dictionary<string, string[]> NativeMembers = new()
    {
        ["shape"] = ["shape", "radius", "strokeColor", "thickness"],
        ["slider"] = ["trackColor", "trackWidth", "thumbColor", "thumbWidth", "thumbHeight", "thumbType", "radius"],
    };
    // Values the generator writes itself, whatever the document says.
    static readonly (string Kind, string Path, JsonNode Value)[] Fixed =
    [
        ("shape", "native.shape", "rectangle"), ("shape", "native.strokeColor", "#00000000"), ("shape", "native.thickness", 0),
        ("label", "textAlign", "middle-left"), ("label", "font.family", "Arial"), ("label", "font.bold", false),
        ("button", "font.family", "Arial"), ("button", "font.bold", false),
        ("slider", "orientation", "left-to-right"), ("slider", "native.thumbType", "ellipse"),
    ];

    /// <summary>The generator input for <paramref name="document"/>; refuses anything it cannot carry over.</summary>
    public static HomeSpec ToHomeSpec(StudioDocument document)
    {
        if (document.Behavior is not null)
            throw new InvalidDataException("Studio/2 projects cannot be exported yet. Keep pages and links in the Studio format.");
        var data = document.Snapshot();
        Only(data, "project", ["profile", "name", "page", "layers"]);
        if (data["profile"]?.GetValue<string>() != Profile)
            throw new InvalidDataException($"The independent export supports only {Profile}, not {data["profile"]}.");
        var page = data["page"] as JsonObject ?? throw new InvalidDataException("Missing page.");
        Only(page, "page", ["key", "name", "objectId", "background"]);
        var layers = data["layers"]!.AsArray().Select(l => l as JsonObject ?? throw new InvalidDataException("Expected a layer.")).ToList();
        if (!layers.Select(l => l["kind"]?.GetValue<string>()).SequenceEqual(Kinds))
            throw new InvalidDataException("The independent export supports only the Home layout: shape, label, button, slider in this order.");

        var objectIds = new HashSet<int> { Id(page, "objectId", "page") };
        var controlIds = new HashSet<int>();
        foreach (var layer in layers)
        {
            string kind = layer["kind"]!.GetValue<string>(), name = layer["name"]?.GetValue<string>() ?? "?";
            Only(layer, name, [.. Common, .. Members[kind]]);
            if (layer["native"] is JsonObject native) Only(native, name + ".native", NativeMembers[kind]);
            if (layer["font"] is JsonObject font) Only(font, name + ".font", ["family", "size", "bold"]);
            if (kind == "button") States(layer, name);
            foreach (var (fixedKind, path, value) in Fixed.Where(f => f.Kind == kind))
                if (!JsonNode.DeepEquals(At(layer, path), value))
                    throw new InvalidDataException($"{name}: {path} = {At(layer, path)?.ToJsonString() ?? "missing"}; the independent export writes {value.ToJsonString()} only.");
            if (!objectIds.Add(Id(layer, "objectId", name)))
                throw new InvalidDataException($"{name}: Object ID {layer["objectId"]} is used twice.");
            if (layer["controlId"] is JsonValue && !controlIds.Add(Id(layer, "controlId", name)))
                throw new InvalidDataException($"{name}: Control ID {layer["controlId"]} is used twice.");
            Rect(layer, name);
        }

        try { return HomeSpec.Parse(data.ToJsonString()); }
        catch (JsonException ex) { throw new InvalidDataException($"Invalid Home data: {ex.Message}"); }
    }

    /// <summary>The GDL bytes. A new project id unless <paramref name="projectId"/> is given, as GUI Designer does on Save As.</summary>
    public static byte[] CreateFile(StudioDocument document, Guid? projectId = null)
    {
        var spec = ToHomeSpec(document);
        try { return HomeGenerator.CreateFile(spec, projectId); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException)
        {
            throw new InvalidDataException($"Independent export refused: {ex.Message}");
        }
    }

    /// <summary>
    /// Writes a new .gdl: never overwrites, writes a temporary file next to the target, reads it back, then moves it.
    /// On any error no output and no temporary file remain.
    /// </summary>
    public static NativeExportResult ExportGdl(StudioDocument document, string output, Guid? projectId = null)
    {
        var full = Path.GetFullPath(output);
        if (!Path.GetExtension(full).Equals(".gdl", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Expected .gdl output.");
        if (File.Exists(full)) throw new IOException($"The file already exists. Choose a new name. {full}");
        var bytes = CreateFile(document, projectId);
        var project = GdlFile.Load(bytes).Project;
        var id = Guid.ParseExact(project.String(project.Root["idField"])!, "D");
        var temp = full + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write)) file.Write(bytes);
            if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(bytes) || GdlFile.Open(temp).Project.Root.TypeName != project.Root.TypeName)
                throw new IOException("Verification of the written file failed.");
            File.Move(temp, full, overwrite: false); // fails if anything took the name meanwhile
        }
        catch (UnauthorizedAccessException ex) { throw new IOException($"Cannot write {full}: {ex.Message}", ex); }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
        return new(full, id, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    static void Only(JsonObject node, string owner, string[] allowed)
    {
        var extra = node.Select(p => p.Key).Where(k => !allowed.Contains(k)).ToList();
        if (extra.Count > 0)
            throw new InvalidDataException($"{owner}: {string.Join(", ", extra)} would be lost; the independent export does not support it yet.");
    }

    static void States(JsonObject button, string name)
    {
        var states = button["states"] as JsonObject ?? throw new InvalidDataException($"{name}: missing states.");
        Only(states, name + ".states", ["normal", "feedback", "pressed"]);
        foreach (var (role, node) in states)
        {
            var state = node as JsonObject ?? throw new InvalidDataException($"{name}: state {role} is not an object.");
            Only(state, $"{name}.{role}", ["name", "text", "fill", "textColor", "textAlign"]);
            if (state["textAlign"]?.GetValue<string>() != "middle-center")
                throw new InvalidDataException($"{name}.{role}: textAlign = {state["textAlign"]}; the independent export writes middle-center only.");
        }
    }

    static JsonNode? At(JsonObject node, string path)
    {
        JsonNode? current = node;
        foreach (var part in path.Split('.')) current = (current as JsonObject)?[part];
        return current;
    }

    static int Id(JsonObject node, string member, string owner)
    {
        if (node[member] is not JsonValue value || !value.TryGetValue<int>(out var id) || id <= 0)
            throw new InvalidDataException($"{owner}: {member} must be a positive whole number.");
        return id;
    }

    static void Rect(JsonObject layer, string name)
    {
        if (layer["rect"] is not JsonArray { Count: 4 } rect || rect.Any(v => v is not JsonValue n || !n.TryGetValue<int>(out _)))
            throw new InvalidDataException($"{name}: rect must be four whole numbers.");
        int x = (int)rect[0]!, y = (int)rect[1]!, w = (int)rect[2]!, h = (int)rect[3]!;
        if (w <= 0 || h <= 0 || x < 0 || y < 0 || x + w > Width || y + h > Height)
            throw new InvalidDataException($"{name}: [{x}, {y}, {w}, {h}] is outside the {Width} × {Height} page.");
    }
}

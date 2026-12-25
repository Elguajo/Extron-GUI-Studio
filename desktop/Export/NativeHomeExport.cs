using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Generation;

namespace Extron.Studio.Export;

public sealed record NativeExportResult(string Path, Guid ProjectId, string Sha256, int Controls);

/// <summary>
/// The independent export refused the document before writing. <see cref="Reason"/> names the rule and
/// <see cref="Args"/> its values, so the window can explain it in the interface language; the message is English.
/// </summary>
public sealed class NativeExportRefusedException(string reason, IReadOnlyList<string> args, string message) : InvalidOperationException(message)
{
    public string Reason { get; } = reason;
    public IReadOnlyList<string> Args { get; } = args;
}

/// <summary>
/// The independent GDL path: StudioDocument → HomeSpec → HomeGenerator.CreateFile, with no ExporterKit, GUI Designer,
/// donor or external process (04-015). Scope is the generator's (05-001): one Studio/1 page on TLP Pro 1025M with
/// one or more shapes, labels, buttons and sliders in any number and order. The Export button uses it (05-001).
/// HomeSpec skips JSON members it does not know, so every member is checked here first: a value the generator
/// would drop or replace is refused instead of being lost silently.
/// </summary>
public static class NativeHomeExport
{
    public const string Profile = "tlp-pro-1025m";
    const int Width = 1280, Height = 800;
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

    static NativeExportRefusedException Refused(string reason, string message, params string[] args) => new(reason, args, message);

    /// <summary>The generator input for <paramref name="document"/>; refuses anything it cannot carry over.</summary>
    public static HomeSpec ToHomeSpec(StudioDocument document)
    {
        if (document.Profile is null)
            throw Refused("NoPanel", "The canvas has a size of its own. Choose a touch panel first: a GDL is written for one.");
        if (document.Behavior is not null)
            throw Refused("Interactive", "Studio/2 projects (pages, popups, links) cannot be exported independently yet; the links would be lost.");
        var data = document.ForPanel().Snapshot();
        Only(data, "project", ["profile", "name", "page", "layers"]);
        var profile = data["profile"]?.GetValue<string>() ?? "";
        if (profile != Profile)
            throw Refused("Profile", $"The independent export supports only {Profile}, not {profile}.", profile);
        var page = data["page"] as JsonObject ?? throw Refused("Invalid", "Missing page.", "page");
        Only(page, page["name"]?.ToString() ?? "page", ["key", "name", "objectId", "background"]);
        var layers = data["layers"]!.AsArray().Select(l => l as JsonObject ?? throw Refused("Invalid", "Expected a layer.", "layer")).ToList();
        if (layers.Count == 0) throw Refused("Empty", "The page has no controls; add at least one.");

        var objectIds = new HashSet<int> { Id(page, "objectId", "page") };
        var controlIds = new HashSet<int>();
        foreach (var layer in layers)
        {
            string kind = layer["kind"]?.ToString() ?? "", name = layer["name"]?.ToString() ?? layer["key"]?.ToString() ?? "?";
            if (!Members.ContainsKey(kind))
                throw Refused("Kind", $"{name}: control kind {kind} is not supported; only shape, label, button and slider.", name, kind);
            Only(layer, name, [.. Common, .. Members[kind]]);
            if (layer["native"] is JsonObject native) Only(native, name, NativeMembers[kind], "native.");
            if (layer["font"] is JsonObject font) Only(font, name, ["family", "size", "bold"], "font.");
            var control = ControlCatalog.Get(kind);
            if (control.HasStates) States(layer, name);
            foreach (var (fixedKind, path, value) in Fixed.Where(f => f.Kind == kind))
                if (!JsonNode.DeepEquals(At(layer, path), value))
                    throw path == "font.bold"
                        ? Refused("Bold", $"{name}: bold text cannot be exported yet.", name)
                        : Refused("Fixed", $"{name}: {path} = {At(layer, path)?.ToJsonString() ?? "missing"}; the independent export writes {value.ToJsonString()} only.",
                        name, path, At(layer, path)?.ToString() ?? "—", value.ToString());
            if (!objectIds.Add(Id(layer, "objectId", name)))
                throw Refused("ObjectIdTwice", $"{name}: Object ID {layer["objectId"]} is used twice.", name, layer["objectId"]!.ToString());
            if (layer["controlId"] is JsonValue && !controlIds.Add(Id(layer, "controlId", name)))
                throw Refused("ControlIdTwice", $"{name}: Control ID {layer["controlId"]} is used twice.", name, layer["controlId"]!.ToString());
            if (control.NeedsControlId && layer["controlId"] is null)
                throw Refused("NoControlId", $"{name}: a {kind} needs a Control ID; without it the processor cannot address it.", name);
            Rect(layer, name);
        }

        try { return HomeSpec.Parse(data.ToJsonString()); }
        catch (JsonException ex) { throw Refused("Invalid", $"Invalid page data: {ex.Message}", ex.Message); }
    }

    /// <summary>The GDL bytes. A new project id unless <paramref name="projectId"/> is given, as GUI Designer does on Save As.</summary>
    public static byte[] CreateFile(StudioDocument document, Guid? projectId = null)
    {
        var spec = ToHomeSpec(document);
        try { return HomeGenerator.CreateFile(spec, projectId); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException)
        {
            throw Refused("Invalid", $"Independent export refused: {ex.Message}", ex.Message);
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
            throw Refused("NotGdl", "Expected .gdl output.", full);
        if (File.Exists(full)) throw Refused("Exists", $"The file already exists. Choose a new name. {full}", full);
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
        return new(full, id, Convert.ToHexString(SHA256.HashData(bytes)), document.ForPanel().Snapshot()["layers"]!.AsArray().Count);
    }

    static void Only(JsonObject node, string owner, string[] allowed, string prefix = "")
    {
        var extra = node.Select(p => prefix + p.Key).Where(k => !allowed.Contains(k[prefix.Length..])).ToList();
        if (extra.Count > 0)
            throw Refused("Lost", $"{owner}: {string.Join(", ", extra)} would be lost; the independent export does not support it yet.",
                owner, string.Join(", ", extra));
    }

    static void States(JsonObject button, string name)
    {
        var states = button["states"] as JsonObject ?? throw Refused("Invalid", $"{name}: missing states.", name + ": states");
        Only(states, name, ["normal", "feedback", "pressed"], "states.");
        foreach (var (role, node) in states)
        {
            var state = node as JsonObject ?? throw Refused("Invalid", $"{name}: state {role} is not an object.", $"{name}: {role}");
            Only(state, name, ["name", "text", "fill", "textColor", "textAlign"], $"states.{role}.");
            if (state["textAlign"]?.GetValue<string>() != "middle-center")
                throw Refused("Fixed", $"{name}.{role}: textAlign = {state["textAlign"]}; the independent export writes middle-center only.",
                    name, "textAlign", state["textAlign"]?.ToString() ?? "—", "middle-center");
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
            throw Refused("BadId", $"{owner}: {member} must be a positive whole number.", owner, member == "objectId" ? "Object ID" : "Control ID");
        return id;
    }

    static void Rect(JsonObject layer, string name)
    {
        if (layer["rect"] is not JsonArray { Count: 4 } rect || rect.Any(v => v is not JsonValue n || !n.TryGetValue<int>(out _)))
            throw Refused("BadRect", $"{name}: rect must be four whole numbers.", name);
        int x = (int)rect[0]!, y = (int)rect[1]!, w = (int)rect[2]!, h = (int)rect[3]!;
        if (w <= 0 || h <= 0 || x < 0 || y < 0 || x + w > Width || y + h > Height)
            throw Refused("Outside", $"{name}: [{x}, {y}, {w}, {h}] is outside the {Width} × {Height} page.", name, $"{x}, {y}, {w} × {h}");
    }
}

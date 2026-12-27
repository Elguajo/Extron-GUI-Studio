using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Editor.Core.Model;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Generation;

namespace Extron.Studio.Export;

public sealed record NativeExportResult(string Path, Guid ProjectId, string Sha256, int Controls);

/// <summary>A link of the project. GDL has no place for it: the program on the processor must do the same (06-011).</summary>
public sealed record LinkToProgram(string Page, string Control, int ControlId, ControlEvent Event, string Target);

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
/// The independent GDL path: Document → ProjectSpec → HomeGenerator.CreateFile, with no ExporterKit, GUI Designer,
/// donor or external process (04-015). Scope is the generator's: pages (06-011) on TLP Pro 1025M with shapes, labels,
/// buttons and sliders in any number and order. The Export button uses it (05-001).
/// ProjectSpec skips JSON members it does not know, so every member is checked here first: a value the generator
/// would drop or replace is refused instead of being lost silently. Links are the exception: no GDL holds any, so
/// they do not stop the export and <see cref="Links"/> lists them for the programmer. Parts of a pixel are rounded
/// (<see cref="GdlSource"/>) and <see cref="Rounded"/> names the controls.
/// </summary>
public static class NativeHomeExport
{
    public const string Profile = "tlp-pro-1025m";
    const int Width = 1280, Height = 800;
    // The processor addresses these by a Control ID
    static readonly string[] Addressed = ["button", "slider"];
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
    public static ProjectSpec ToSpec(Document document)
    {
        if (document.Preset is null)
            throw Refused("NoPanel", "The canvas has a size of its own. Choose a touch panel first: a GDL is written for one.");
        var data = GdlSource.Of(document);
        Only(data, "project", document.Behavior is null ? ["profile", "name", "page", "layers"]
            : ["profile", "name", "startPage", "offline", "pages", "popups", "resources", "links"]);
        var profile = data["profile"]?.GetValue<string>() ?? "";
        if (profile != Profile)
            throw Refused("Profile", $"The independent export supports only {Profile}, not {profile}.", profile);
        if (document.Behavior is null)
            data = new()
            {
                ["profile"] = profile, ["name"] = data["name"]?.DeepClone(), ["startPage"] = data["page"]?["key"]?.DeepClone(),
                ["pages"] = new JsonArray(new JsonObject { ["page"] = data["page"]?.DeepClone(), ["layers"] = data["layers"]!.DeepClone() }),
            };
        else
        {
            if (data["popups"]!.AsArray() is { Count: > 0 } popups)
                throw Refused("Popups", "Popups cannot be exported yet.", string.Join(", ", popups.Select(p => p!["page"]!["name"]!.ToString())));
            // A project that never had an Offline Page has none
            if (data["offline"]?["enabled"]!.GetValue<bool>() == true) throw Refused("Offline", "The Offline Page cannot be exported yet.");
            if (data["resources"] is JsonArray { Count: > 0 }) throw Refused("Lost", "The project's images would be lost.", "project", "resources");
        }

        var screens = data["pages"]!.AsArray().Select(screen => (
            Page: screen!["page"] as JsonObject ?? throw Refused("Invalid", "Missing page.", "page"),
            Layers: screen["layers"]!.AsArray().Select(l => l as JsonObject ?? throw Refused("Invalid", "Expected a layer.", "layer")).ToList())).ToList();
        if (screens.All(screen => screen.Layers.Count == 0)) throw Refused("Empty", "The project has no controls; add at least one.");
        static string Name(JsonObject node) => node["name"]?.ToString() ?? node["key"]?.ToString() ?? "?";

        var objectIds = new HashSet<int>();
        var controlIds = new HashSet<int>();
        foreach (var (page, _) in screens)
        {
            Only(page, Name(page), ["key", "name", "objectId", "background"]);
            if (!objectIds.Add(Id(page, "objectId", Name(page), LargestPage)))
                throw Refused("ObjectIdTwice", $"{Name(page)}: Object ID {page["objectId"]} is used twice.", Name(page), page["objectId"]!.ToString());
        }
        foreach (var (page, layer) in screens.SelectMany(screen => screen.Layers.Select(layer => (screen.Page, layer))))
        {
            // Pages often have controls of one name, as Back
            string kind = layer["kind"]?.ToString() ?? "", name = screens.Count == 1 ? Name(layer) : $"{Name(page)} · {Name(layer)}";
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
            if (layer["controlId"] is JsonValue && !controlIds.Add(Id(layer, "controlId", name, LargestControl)))
                throw Refused("ControlIdTwice", $"{name}: Control ID {layer["controlId"]} is used twice.", name, layer["controlId"]!.ToString());
            if (Addressed.Contains(kind) && layer["controlId"] is null)
                throw Refused("NoControlId", $"{name}: a {kind} needs a Control ID; without it the processor cannot address it.", name);
            Rect(layer, name);
        }

        try { return ProjectSpec.Parse(data.ToJsonString()); }
        catch (JsonException ex) { throw Refused("Invalid", $"Invalid page data: {ex.Message}", ex.Message); }
    }

    /// <summary>
    /// What the program on the processor has to do instead of the project's links, in their order. A link that lost
    /// an end does nothing in Studio either and is left out.
    /// </summary>
    public static IReadOnlyList<LinkToProgram> Links(Document document)
    {
        if (document.Behavior is not { } behavior) return [];
        var data = GdlSource.Of(document);
        var pages = data["pages"]!.AsArray().Select(screen => screen!.AsObject()).ToList();
        var names = pages.ToDictionary(screen => screen["page"]!["key"]!.GetValue<string>(), screen => screen["page"]!["name"]!.GetValue<string>());
        var controls = pages.SelectMany(screen => screen["layers"]!.AsArray().Select(layer => (Page: screen["page"]!["name"]!.GetValue<string>(), Layer: layer!.AsObject())))
            .ToDictionary(control => control.Layer["key"]!.GetValue<string>());
        return [.. behavior.Links.Where(link => controls.ContainsKey(link.Source) && names.ContainsKey(link.Target)).Select(link =>
        {
            var (page, layer) = controls[link.Source];
            return new LinkToProgram(page, layer["name"]!.GetValue<string>(), layer["controlId"]?.GetValue<int>() ?? 0, link.Event, names[link.Target]);
        })];
    }

    /// <summary>The controls whose place or size a GDL gets rounded to whole pixels, with their page if there are several.</summary>
    public static IReadOnlyList<string> Rounded(Document document)
    {
        var data = document.Snapshot();
        var screens = document.Behavior is null ? [data] : data["pages"]!.AsArray().Select(screen => screen!.AsObject()).ToList();
        return [.. from screen in screens
                   from layer in screen["layers"]!.AsArray().OfType<JsonObject>()
                   where GdlSource.Fraction(layer) is not null
                   select screens.Count == 1 ? $"{layer["name"]}" : $"{screen["page"]!["name"]} · {layer["name"]}"];
    }

    /// <summary>The GDL bytes. A new project id unless <paramref name="projectId"/> is given, as GUI Designer does on Save As.</summary>
    public static byte[] CreateFile(Document document, Guid? projectId = null) => CreateFile(ToSpec(document), projectId);

    static byte[] CreateFile(ProjectSpec spec, Guid? projectId)
    {
        try { return HomeGenerator.CreateFile(spec, projectId); }
        catch (Exception ex) when (ex is ArgumentException or FormatException or NotSupportedException or OverflowException)
        {
            throw Refused("Invalid", $"Independent export refused: {ex.Message}", ex.Message);
        }
    }

    /// <summary>
    /// Writes a new .gdl: never overwrites, writes a temporary file next to the target, reads it back, then moves it.
    /// On any error no output and no temporary file remain.
    /// </summary>
    public static NativeExportResult ExportGdl(Document document, string output, Guid? projectId = null)
    {
        var full = Path.GetFullPath(output);
        if (!Path.GetExtension(full).Equals(".gdl", StringComparison.OrdinalIgnoreCase))
            throw Refused("NotGdl", "Expected .gdl output.", full);
        if (File.Exists(full)) throw Refused("Exists", $"The file already exists. Choose a new name. {full}", full);
        var spec = ToSpec(document);
        var bytes = CreateFile(spec, projectId);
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
        return new(full, id, Convert.ToHexString(SHA256.HashData(bytes)), spec.Pages.Sum(page => page.Layers.Count));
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

    // A GDL has 16 bits for a Control ID and for the start page, and 65535 is its Offline Page. The Object ID of a control has 64.
    const int LargestControl = 65535, LargestPage = 65534;

    static int Id(JsonObject node, string member, string owner, int largest = int.MaxValue)
    {
        string label = member == "objectId" ? "Object ID" : "Control ID";
        if (node[member] is JsonValue value && value.TryGetValue<int>(out var id) && id > 0)
            return id <= largest ? id : throw Refused("IdRange", $"{owner}: {label} must be a whole number from 1 to {largest}, and it is {id}.", owner, label, $"{largest}", $"{id}");
        throw Refused("BadId", $"{owner}: {member} must be a positive whole number.", owner, label);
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

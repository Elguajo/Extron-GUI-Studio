using Editor.Core.Model;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Extron.Studio.Sgdl;

// A project in the structure sgdl/0.1 (06-008, docs/format/SGDL_SPEC.ru.md): placements of shared components, styles,
// links and the maker's tables. The structure is still a proposal, so the editor does not use it yet. As with
// StudioDocument, every edit makes a new project through the constructor and a broken one never exists. The JSON is
// kept as it was read, with fields this Studio does not know.
public sealed partial class SgdlProject
{
    public const string Format = "sgdl/0.1";
    private const string Touchlink = "extron-touchlink";
    private static readonly string[] States = ["normal", "pressed", "feedback"];
    private static readonly string[] StyleFields = ["fill", "textColor", "textAlign"];
    private static readonly string[] Arrays = ["screens", "assets", "styles", "components", "links"];

    // What a control has when its file says nothing (section 4)
    private static readonly Dictionary<string, string> Defaults = new(StringComparer.Ordinal)
    {
        ["button"] = """{"font":{"family":"Arial","size":16,"bold":false},"radius":0}""",
        ["label"] = """{"font":{"family":"Arial","size":16,"bold":false},"textColor":"#FFFFFF","textAlign":"middle-left"}""",
        ["shape"] = """{"outline":"rectangle","radius":0,"strokeWidth":0}""",
        ["slider"] = """{"orientation":"left-to-right","trackColor":"#808080","trackWidth":4,"trackRadius":0,"thumbColor":"#FFFFFF","thumbWidth":16,"thumbHeight":16,"thumbType":"ellipse"}""",
    };
    private const string StateDefaults = """{"text":"","fill":"#00000000","textColor":"#FFFFFF","textAlign":"middle-center"}""";

    private readonly JsonObject data;
    private readonly Dictionary<string, JsonObject> styles = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonObject> components = new(StringComparer.Ordinal);
    private readonly Dictionary<string, JsonObject> controls = new(StringComparer.Ordinal);

    public string Name => Text(data, "name")!;
    public CanvasSize Size { get; }
    public BehaviorGraph Behavior { get; }
    // The panel the numbers belong to; a free canvas has none
    public string? Profile => data["targets"]![Touchlink] is { } target ? Text(target, "profile") : null;
    public IReadOnlyCollection<string> Controls => controls.Keys;

    [GeneratedRegex("^#[0-9A-Fa-f]{6}([0-9A-Fa-f]{2})?\\z")]
    private static partial Regex ColorPattern();

    [GeneratedRegex("^(top|middle|bottom)-(left|center|right)\\z")]
    private static partial Regex AlignPattern();

    public static SgdlProject Read(byte[] file) => new(SgdlPackage.Read(file));

    public static SgdlProject From(JsonObject project) => new(project.DeepClone().AsObject());

    public bool SameAs(SgdlProject other) => ReferenceEquals(this, other) || JsonNode.DeepEquals(data, other.data);

    public JsonObject Snapshot() => data.DeepClone().AsObject();

    // Read back before anyone gets the bytes
    public byte[] Write()
    {
        byte[] file = SgdlPackage.Write(data);
        return JsonNode.DeepEquals(Read(file).data, data) ? file : throw new InvalidOperationException("The .sgdl file does not hold the project it was made from.");
    }

    // The control as it is shown: what is common, the style, the component's or its own fields, the values of this placement
    public JsonObject Control(string id)
    {
        var placement = Find(controls, id, "control");
        var instance = placement["instance"];
        var component = instance is null ? null : components[Text(instance, "component")!];
        var shown = (component?["template"] ?? placement).DeepClone().AsObject();
        var defaults = JsonNode.Parse(Defaults[Text(shown, "type")!])!.AsObject();
        if (shown["font"] is JsonObject font) Fill(font, defaults["font"]!.AsObject());
        Fill(shown, defaults);
        foreach (var state in StatesOf(shown))
        {
            if (Text(state, "style") is { } style) Fill(state, styles[style]["values"]!.AsObject());
            state.Remove("style");
            Fill(state, StateDefaults);
        }
        if (instance is not null)
        {
            foreach (var (name, value) in instance["values"]!.AsObject())
                foreach (var path in component!["parameters"]![name]!["paths"]!.AsArray()) Put(shown, path!.GetValue<string>(), value);
            foreach (var (name, value) in placement)
                if (name != "instance") shown[name] = value?.DeepClone();
        }
        return shown;
    }

    public SgdlProject WithStyle(string style, string field, string value) =>
        Edit(p => p.Find(p.styles, style, "style")["values"]![field] = value);

    // Changes the component, and with it every placement that has no value of its own there
    public SgdlProject WithTemplate(string component, string path, JsonNode value) => Edit(p =>
    {
        var template = p.Find(p.components, component, "component")["template"]!.AsObject();
        if (Allowed(path, Text(template, "type")!) is null) throw Wrong($"'{path}' is not a field of component '{component}' that can be changed.");
        Put(template, path, value);
    });

    // null: back to the component's value
    public SgdlProject WithValue(string control, string parameter, JsonNode? value) => Edit(p =>
    {
        if (p.Find(p.controls, control, "control")["instance"]?["values"] is not JsonObject values) throw Wrong($"'{control}' is not made from a component.");
        if (value is null) values.Remove(parameter);
        else values[parameter] = value.DeepClone();
    });

    private SgdlProject Edit(Action<SgdlProject> change)
    {
        var copy = new SgdlProject(Snapshot());
        change(copy);
        return new SgdlProject(copy.data);
    }

    private SgdlProject(JsonObject data)
    {
        this.data = data;
        if (Text(data, "format") is not { } format) throw Broken($"{SgdlPackage.ProjectEntry} does not name its format");
        if (format != Format) throw new SgdlException(SgdlError.Version, $"This project needs a Studio that reads {format}. The file was not changed.");
        if (data["requires"] is not JsonArray requires) throw Broken("requires is missing");
        if (requires.Count > 0 || data.ContainsKey("signals"))
            throw new SgdlException(SgdlError.Version, $"This project needs what this Studio cannot do yet: {(requires.Count > 0 ? string.Join(", ", requires) : "signals")}. The file was not changed.");
        if (string.IsNullOrWhiteSpace(Text(data, "name"))) throw Broken("the project has no name");
        try { Size = ProjectFormat.Canvas(data["canvas"]); }
        catch (InvalidDataException ex) { throw Broken(ex.Message.TrimEnd('.'), ex); }
        foreach (string field in Arrays)
            if (data[field] is not JsonArray array || array.Any(item => item is not JsonObject)) throw Broken($"{field} is not a list of objects");
        if (data["targets"] is not JsonObject) throw Broken("targets is missing");
        if (data["assets"]!.AsArray().Count > 0) throw new SgdlException(SgdlError.Resource, "This Studio cannot read pictures inside .sgdl yet.");

        foreach (var style in Items("styles"))
        {
            Register(styles, style, "style");
            if (style["values"] is not JsonObject values || values.Any(value => !StyleFields.Contains(value.Key))) throw Broken($"style '{Text(style, "id")}' may set only {string.Join(", ", StyleFields)}");
            Looks(values, $"style '{Text(style, "id")}'");
        }
        foreach (var component in Items("components")) CheckComponent(component);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var screen in Items("screens")) CheckScreen(screen, ids);
        CheckScreens();
        Behavior = Links();
        CheckTargets(ids);
    }

    private void CheckComponent(JsonObject component)
    {
        Register(components, component, "component");
        string owner = $"component '{Text(component, "id")}'";
        if (component["template"] is not JsonObject template || component["parameters"] is not JsonObject parameters) throw Broken($"{owner} needs template and parameters");
        if (new[] { "id", "name", "rect", "instance" }.FirstOrDefault(template.ContainsKey) is { } own) throw Broken($"{owner} has '{own}', which belongs to a placement");
        CheckControl(template, owner);
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (name, parameter) in parameters)
        {
            if (parameter is not JsonObject || parameter["paths"] is not JsonArray { Count: > 0 } paths || Text(parameter, "type") is not { } type) throw Wrong($"Parameter '{name}' of {owner} needs type and paths.");
            foreach (var path in paths)
                if (path?.GetValueKind() != JsonValueKind.String || Allowed(path.GetValue<string>(), Text(template, "type")!) != type || !taken.Add(path.GetValue<string>()))
                    throw Wrong($"Parameter '{name}' of {owner} cannot change {path?.ToJsonString() ?? "null"}.");
        }
    }

    private void CheckScreen(JsonObject screen, HashSet<string> ids)
    {
        Take(ids, screen, "screen");
        string id = Text(screen, "id")!;
        if (Text(screen, "role") is not ("page" or "popup" or "offline") || screen["controls"] is not JsonArray list) throw Broken($"screen '{id}' needs a role and controls");
        if (Text(screen, "role") == "offline" && screen["enabled"]?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False)) throw Broken($"screen '{id}' does not say whether it is enabled");
        Looks(screen, $"screen '{id}'");
        foreach (var node in list)
        {
            if (node is not JsonObject control) throw Broken($"a control of screen '{id}' is not an object");
            Take(ids, control, "control");
            string owner = $"control '{Text(control, "id")}' on '{id}'";
            controls.Add(Text(control, "id")!, control);
            if (control["rect"] is not JsonArray { Count: 4 } rect || !rect.All(side => Whole(side) is not null) || Whole(rect[2]) < 1 || Whole(rect[3]) < 1) throw Broken($"{owner} has no correct rect");
            if (control.ContainsKey("bind")) throw new SgdlException(SgdlError.Version, $"This project needs what this Studio cannot do yet: bind of {owner}. The file was not changed.");
            if (control.ContainsKey("instance") == control.ContainsKey("type")) throw Broken($"{owner} needs either type or instance");
            if (control.ContainsKey("type")) CheckControl(control, owner);
            else CheckInstance(control, owner);
            if (new[] { "locked", "hidden" }.FirstOrDefault(flag => control.ContainsKey(flag) && !IsFlag(control[flag])) is { } wrong) throw Broken($"{wrong} of {owner} is not true or false");
        }
    }

    private void CheckInstance(JsonObject control, string owner)
    {
        if (control["instance"] is not JsonObject instance || instance["values"] is not JsonObject values || Text(instance, "component") is not { } id) throw Broken($"{owner} needs component and values");
        if (!components.TryGetValue(id, out var component)) throw Missing($"{owner} is made from component '{id}', which is not in the project.");
        foreach (var (name, value) in values)
        {
            if (component["parameters"]![name] is not { } parameter) throw Wrong($"{owner} sets '{name}', which component '{id}' does not have.");
            string? text = value?.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;
            if (Text(parameter, "type") == "asset" && text is not null) throw Missing($"{owner} uses picture '{text}', which is not in the project.");
            if (text is null || Text(parameter, "type") == "color" && !ColorPattern().IsMatch(text)) throw Wrong($"{owner} has a wrong value for '{name}'.");
        }
    }

    private void CheckControl(JsonObject control, string owner)
    {
        string? type = Text(control, "type");
        if (type is null || !Defaults.ContainsKey(type)) throw new SgdlException(SgdlError.Version, $"This Studio does not know the type '{type}' of {owner}. The file was not changed.");
        Looks(control, owner);
        bool whole = type switch
        {
            "button" => control["states"] is JsonObject { Count: 3 } states && States.All(state => states[state] is JsonObject),
            "label" => Text(control, "text") is not null,
            "shape" => Text(control, "fill") is not null,
            _ => Text(control, "fill") is not null && Number(control["min"]) is { } min && Number(control["max"]) is { } max && min < max
        };
        if (!whole) throw Broken($"{owner} lacks what a {type} needs");
        CheckOptions(control, type, owner);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var state in StatesOf(control))
        {
            if (Text(state, "name") is not { Length: > 0 } name || !names.Add(name)) throw Broken($"the states of {owner} need names of their own");
            Looks(state, owner);
            if (state.ContainsKey("image")) throw Missing($"{owner} uses picture '{Text(state, "image")}', which is not in the project.");
            if (state.ContainsKey("style") && !styles.ContainsKey(Text(state, "style") ?? "")) throw Missing($"{owner} uses style '{Text(state, "style")}', which is not in the project.");
        }
    }

    // What section 4 lets a type leave out must still be correct when it is there
    private static void CheckOptions(JsonObject control, string type, string owner)
    {
        bool Correct(string field) => (type, field) switch
        {
            ("button" or "label", "font") => control[field] is JsonObject font && (!font.ContainsKey("family") || !string.IsNullOrWhiteSpace(Text(font, "family"))) &&
                (!font.ContainsKey("size") || Number(font["size"]) > 0) && (!font.ContainsKey("bold") || IsFlag(font["bold"])),
            ("button" or "shape", "radius") or ("shape", "strokeWidth") or ("slider", "trackRadius") => Number(control[field]) >= 0,
            ("slider", "trackWidth" or "thumbWidth" or "thumbHeight") => Number(control[field]) > 0,
            ("shape", "outline") or ("slider", "thumbType") => Text(control, field) is "rectangle" or "ellipse",
            ("slider", "orientation") => Text(control, field) is "left-to-right" or "right-to-left" or "top-to-bottom" or "bottom-to-top",
            _ => true  // checked elsewhere, or not known to this Studio and kept
        };
        if (control.Select(field => field.Key).FirstOrDefault(field => !Correct(field)) is { } wrong) throw Broken($"{wrong} of {owner} is not correct");
    }

    private void CheckScreens()
    {
        if (Items("screens").Count(screen => Text(screen, "role") == "offline") > 1) throw Broken("there is more than one offline screen");
        if (Items("screens").GroupBy(screen => Text(screen, "name"), StringComparer.OrdinalIgnoreCase).FirstOrDefault(same => same.Count() > 1) is { } twice) throw Broken($"two screens are named '{twice.Key}'");
        if (!Items("screens").Any(screen => Text(screen, "role") == "page" && Text(screen, "id") == Text(data, "start"))) throw Missing($"The project starts at '{Text(data, "start")}', which is not one of its pages.");
    }

    // Try and its rules are the ones Studio has: the graph gets the screens, which controls are buttons, and the links
    private BehaviorGraph Links()
    {
        JsonArray Role(string role) => [.. Items("screens").Where(screen => Text(screen, "role") == role).Select(screen => new JsonObject
        {
            ["page"] = new JsonObject { ["key"] = Text(screen, "id") },
            ["layers"] = new JsonArray([.. screen["controls"]!.AsArray().Select(control => new JsonObject { ["key"] = Text(control, "id"), ["kind"] = TypeOf(control!.AsObject()) })])
        })];
        var view = new JsonObject { ["startPage"] = Text(data, "start"), ["pages"] = Role("page"), ["popups"] = Role("popup"), ["links"] = new JsonArray() };
        if (Role("offline") is [{ } offline]) view["offline"] = offline.DeepClone();
        foreach (var link in Items("links"))
        {
            var row = link.DeepClone().AsObject();
            row.Remove("id");
            row["key"] = Text(link, "id");
            view["links"]!.AsArray().Add(row);
        }
        BehaviorGraph graph;
        try { graph = ProjectFormat.Links(view); }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or JsonException) { throw Broken($"links: {ex.Message.TrimEnd('.')}", ex); }
        return graph.Issues is [var issue, ..] ? throw Missing($"Link '{issue.LinkKey}' has a wrong {issue.Field}: '{issue.MissingOrInvalidKey}'.") : graph;
    }

    // Numbers that clash or a missing profile stop the export of GDL, not the project
    private void CheckTargets(HashSet<string> ids)
    {
        if (!data["targets"]!.AsObject().TryGetPropertyValue(Touchlink, out var target)) return;
        if (target is not JsonObject table || table["objects"] is not JsonObject objects || (table.ContainsKey("profile") && string.IsNullOrWhiteSpace(Text(table, "profile"))))
            throw new SgdlException(SgdlError.Target, $"The table {Touchlink} is not correct.");
        foreach (var (id, numbers) in objects)
        {
            if (!ids.Contains(id)) throw Missing($"The table {Touchlink} has numbers for '{id}', which is not in the project.");
            if (numbers is not JsonObject || Whole(numbers["objectId"]) is null || (numbers["controlId"] is { } control && Whole(control) is null))
                throw new SgdlException(SgdlError.Target, $"The table {Touchlink} has wrong numbers for '{id}'.");
        }
    }

    private IEnumerable<JsonObject> Items(string field) => data[field]!.AsArray().Select(item => item!.AsObject());

    private string? TypeOf(JsonObject control) => Text(control["instance"] is { } instance ? components[Text(instance, "component")!]["template"] : control, "type");

    private static IEnumerable<JsonObject> StatesOf(JsonObject control) =>
        Text(control, "type") == "button" ? States.Select(state => control["states"]![state]!.AsObject()) : [];

    // The kind of parameter that may write a field, or null
    private static string? Allowed(string path, string type)
    {
        string[] parts = path.Split('/');
        string? field = parts is ["", var direct] && type != "button" ? direct
            : parts is ["", "states", var state, var inState] && type == "button" && States.Contains(state) ? inState : null;
        return (field, type) switch
        {
            ("text", "button" or "label") => "string",
            ("fill", "button" or "shape" or "slider") or ("textColor", "button" or "label") => "color",
            ("image", "button") => "asset",
            _ => null
        };
    }

    private static void Put(JsonObject control, string path, JsonNode? value)
    {
        string[] parts = path[1..].Split('/');
        JsonNode at = control;
        foreach (string part in parts[..^1]) at = at[part]!;
        at[parts[^1]] = value?.DeepClone();
    }

    private static void Fill(JsonObject target, string defaults) => Fill(target, JsonNode.Parse(defaults)!.AsObject());

    private static void Fill(JsonObject target, JsonObject from)
    {
        foreach (var (name, value) in from)
            if (!target.ContainsKey(name)) target[name] = value?.DeepClone();
    }

    private static void Looks(JsonObject of, string owner)
    {
        foreach (string field in new[] { "fill", "textColor", "background", "stroke", "trackColor", "thumbColor" })
            if (of.ContainsKey(field) && !ColorPattern().IsMatch(Text(of, field) ?? "")) throw Broken($"{field} of {owner} is not a color like #RRGGBB");
        if (of.ContainsKey("textAlign") && !AlignPattern().IsMatch(Text(of, "textAlign") ?? "")) throw Broken($"textAlign of {owner} is not correct");
        if (of.ContainsKey("text") && Text(of, "text") is null) throw Broken($"text of {owner} is not a string");
    }

    private static void Register(Dictionary<string, JsonObject> into, JsonObject item, string what)
    {
        Named(item, what);
        if (!into.TryAdd(Text(item, "id")!, item)) throw Twice(what, item);
    }

    private static void Take(HashSet<string> ids, JsonObject item, string what)
    {
        Named(item, what);
        if (!ids.Add(Text(item, "id")!)) throw Twice(what, item);
    }

    private static void Named(JsonObject item, string what)
    {
        if (!ProjectFormat.IsKey(Text(item, "id"))) throw new SgdlException(SgdlError.Identity, $"A {what} has no correct id: '{Text(item, "id")}'.");
        if (string.IsNullOrWhiteSpace(Text(item, "name"))) throw Broken($"{what} '{Text(item, "id")}' has no name");
    }

    private JsonObject Find(Dictionary<string, JsonObject> among, string id, string what) =>
        among.TryGetValue(id, out var found) ? found : throw new InvalidOperationException($"There is no {what} '{id}'.");

    private static string? Text(JsonNode? node, string field) =>
        node is JsonObject item && item[field] is JsonValue value && value.GetValueKind() == JsonValueKind.String ? value.GetValue<string>() : null;

    private static int? Whole(JsonNode? node) => node is JsonValue value && value.TryGetValue(out int number) ? number : null;

    private static double? Number(JsonNode? node) => node?.GetValueKind() == JsonValueKind.Number &&
        double.Parse(node.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture) is var number && double.IsFinite(number) ? number : null;

    private static bool IsFlag(JsonNode? node) => node?.GetValueKind() is JsonValueKind.True or JsonValueKind.False;

    private static SgdlException Broken(string why, Exception? inner = null) => new(SgdlError.Package, $"This .sgdl project is not correct: {why}.", inner);
    private static SgdlException Missing(string message) => new(SgdlError.Reference, message);
    private static SgdlException Wrong(string message) => new(SgdlError.Parameter, message);
    private static SgdlException Twice(string what, JsonObject item) => new(SgdlError.Identity, $"The id '{Text(item, "id")}' of a {what} is used twice.");
}

using Editor.Core.Editing;
using Editor.Core.Model;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Agent;

public enum CommandEffect { Edit, Delete }

// One edit an agent may ask for: its name, what it does and the JSON Schema of its fields.
public sealed record CommandInfo(string Name, string Summary, CommandEffect Effect, JsonObject Parameters);

// The edits agents may make (04-004, docs/research/agents). Every channel uses this one list: the MCP server,
// a command line, the built-in assistant of v3.0 and the tests. Each operation calls the same Document method
// as the editor, so the document's own checks apply; nothing here writes the document's JSON directly.
// The numbers of an integration are always given by the core, never by the agent.
public static class EditorCommands
{
    private const string LayerField = "The layer's key, as editor_overview lists it.";
    private const string LayersField = "The layers' keys, all on one screen.";
    private const string KeyField = "Optional: the key of one of these layers. It stays where it is and the others are arranged by it.";
    private const string EvenField = "The keys of all layers of the row, column or grid; tidyLayers makes one.";
    private static readonly string Kinds = string.Join(", ", ControlCatalog.All.SkipLast(1).Select(kind => kind.Key)) + " or " + ControlCatalog.All[^1].Key;
    private const string Value = "The new value as text: words, a whole number or a colour #RRGGBB or #AARRGGBB.";

    // With the special screen of a program that makes one, beside the start page
    public static IReadOnlyList<CommandInfo> Operations => ProjectSetup.Current.Special is not { } special ? Common
        : [.. Common.TakeWhile(op => op.Name != "setPreset"),
            new(special.Operation, $"Switches the {special.Name} on or off.", CommandEffect.Edit, Schema(("enabled", "boolean", special.Meaning))),
            .. Common.SkipWhile(op => op.Name != "setPreset")];

    private static readonly IReadOnlyList<CommandInfo> Common =
    [
        new("addPage", "Adds a page at the end with the next free key. Result: key.", CommandEffect.Edit,
            Schema(("name", "string", "The page name, unique among screens."))),
        new("addPopup", "Adds a popup with the next free key. Result: key.", CommandEffect.Edit,
            Schema(("name", "string", "The popup name, unique among screens."))),
        new("duplicateScreen", "Copies a page or popup right after it: new keys and numbers, the links of its buttons are copied, links to the original stay with it. Result: key.", CommandEffect.Edit,
            Schema(("screen", "string", "A page or popup key."))),
        new("reorderScreen", "Puts a page elsewhere among the pages, or a popup among the popups. An exported file lists them in this order.", CommandEffect.Edit,
            Schema(("screen", "string", "A page or popup key."), ("index", "integer", "Its place among those of its kind, 0 is the first."))),
        new("deleteScreen", "Deletes a page or popup with its layers, their links and every link that leads to it. The last page stays; if the start page goes, the first page left is the start page. Result: links, how many went.", CommandEffect.Delete,
            Schema(("screen", "string", "A page or popup key."))),
        new("setStartPage", "Makes a page the start page, the one the project opens on.", CommandEffect.Edit,
            Schema(("page", "string", "A page key (not a popup)."))),
        new("setPreset", "Gives a project with a canvas of its own size (preset null) a canvas preset; rects stay as they are.", CommandEffect.Edit,
            Schema(("profile", "string", "A preset editor_commands lists."))),
        new("setCanvasSize", "Changes the size of a canvas that has no preset (preset null).", CommandEffect.Edit,
            Schema(("width", "integer", $"1 to {DocumentRules.LargestCanvas} pixels."), ("height", "integer", $"1 to {DocumentRules.LargestCanvas} pixels."))),
        new("setScreenProperty", "Renames a page or popup or sets a screen's background.", CommandEffect.Edit,
            Schema(("screen", "string", "The page or popup key."), ("field", "string", "name or background."), ("value", "string", Value))),
        new("addControl", $"Adds a {Kinds} in front of a screen's layers; the editor gives its key. Result: key.", CommandEffect.Edit,
            Schema(("screen", "string", "The page or popup key."), ("kind", "string", Kinds + "."),
                ("x", "number", "Left edge in pixels."), ("y", "number", "Top edge in pixels."),
                ("width", "number", "At least 1."), ("height", "number", "At least 1."))),
        new("setProperty", "Changes one field of a layer. Read the layer first: only fields it has can change; its IDs cannot.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField),
                ("field", "string", "A path in the layer: name, text, textColor, fillColor, font.size, native.radius, min, max, states.normal.text, states.pressed.fill and alike."),
                ("value", "string", Value))),
        new("setText", "Changes the words of a label or a button, as typing on the canvas does. While a button says the same in all its states, all of them get the new words; otherwise Normal alone does.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("text", "string", "The new words, one line."))),
        new("setRect", "Places and resizes a layer.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("x", "number", "Left edge in pixels."), ("y", "number", "Top edge in pixels."),
                ("width", "number", "At least 1."), ("height", "number", "At least 1."))),
        new("moveLayer", "Shifts a layer by dx, dy pixels.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("dx", "number", "Pixels to the right."), ("dy", "number", "Pixels down."))),
        new("placeLayer", "Puts a layer's top-left corner at x, y; its size stays.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("x", "number", "Left edge in pixels."), ("y", "number", "Top edge in pixels."))),
        new("reorderLayer", "Puts a layer just above or below another layer of the same screen.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("target", "string", "The layer to place it next to."),
                ("above", "boolean", "true: in front of target; false: behind it."))),
        new("moveLayerToScreen", "Moves a layer to another screen, keeping its key, IDs and links.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField), ("screen", "string", "The target page or popup key."),
                ("index", "integer", "Its place in the target screen, 0 = backmost."))),
        new("duplicateLayer", "Copies a layer 12 px lower right with new IDs and the same links. Result: key.", CommandEffect.Edit,
            Schema(("layer", "string", LayerField))),
        new("deleteLayer", "Deletes a layer together with the links that start at it.", CommandEffect.Delete,
            Schema(("layer", "string", LayerField))),
        new("moveLayers", "Shifts several layers of one screen together by dx, dy pixels.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("dx", "number", "Pixels to the right."), ("dy", "number", "Pixels down."))),
        new("stepLayers", "Moves several layers of one screen one step forward or backward; the group keeps its own order.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("forward", "boolean", "true: toward the front; false: toward the back."))),
        new("stackLayers", "Moves several layers of one screen all the way to the front or the back; the group keeps its own order.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("front", "boolean", "true: in front of every other layer; false: behind them."))),
        new("reorderLayers", "Puts several layers together just above or below another layer of their screen; the group keeps its own order.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("target", "string", "The layer to place them next to, not one of them."),
                ("above", "boolean", "true: in front of target; false: behind it."))),
        new("lockLayers", "Locks layers of one screen or unlocks them. A locked layer refuses to be moved or resized; its other fields can change.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("locked", "boolean", "true: lock; false: unlock."))),
        new("hideLayers", "Hides layers of one screen or shows them again. Only for the work in the editor: a hidden layer is not drawn and not pressed in Try.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("hidden", "boolean", "true: hide; false: show."))),
        new("groupLayers", "Makes two or more layers of one screen a group that is taken together on the canvas. Only for the work in the editor: their order and keys stay as they were.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField))),
        new("nameGroup", "Names the group the given layers belong to. Only for the work in the editor.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("name", "string", "The name, not empty."))),
        new("ungroupLayers", "Takes apart every group the given layers belong to; the layers stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField))),
        new("copyLayersToScreens", "Copies layers of one screen to the same place on other screens, in front, with new IDs and the same links; a button that hides the popup it lies on hides the copy's popup. Result: keys, screen by screen, back to front.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("screens", "array", "The keys of the target pages or popups."))),
        new("alignLayers", "Lines up layers of one screen by their common frame, or a single layer by its screen; sizes, IDs and links stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("align", "string", "left, horizontalCenter, right, top, verticalCenter or bottom."), ("keyObject", "string?", KeyField))),
        new("alignLayersToScreen", "Moves the layers as one group to an edge or the centre of their screen; their places to each other, sizes, IDs and links stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("align", "string", "left, horizontalCenter, right, top, verticalCenter or bottom."))),
        new("matchLayers", "Gives layers of one screen the width, the height or both of one of them; their top left corners stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("like", "string", "The key of the layer whose size the others take."), ("axis", "string", "horizontal: the width; vertical: the height; both."))),
        new("scaleLayers", "Stretches two or more layers of one screen together into a new common frame: places and sizes change in proportion, font sizes, IDs and links stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("x", "number", "Left side of the new frame."), ("y", "number", "Its top."), ("width", "number", "Its width, 1 or more."), ("height", "number", "Its height, 1 or more."))),
        new("tidyLayers", "Puts two or more scattered layers of one screen into a row, a column or a grid with even gaps, read line by line; sizes, IDs, links and the group's top left corner stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("shape", "string", "row, column or grid."))),
        new("turnLayers", "Turns layers of one screen a quarter to the right or mirrors them, as one picture about the middle of their common frame. A slider takes its new direction, a mirrored text its other side; texts stay level, IDs and links stay. No angle is kept.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("turn", "string", "right, flipHorizontal or flipVertical."))),
        new("copyLook", "Gives layers of one screen the look of a layer: font, colours of every state, text alignment, corners and lines. Texts, places, IDs and ranges stay. A layer of another kind takes the font alone.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("from", "string", "The key of the layer to take the look from, on any screen."))),
        new("setProperties", "Changes one field of several layers of one screen to the same value: every layer takes it or none does. IDs cannot be changed.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("field", "string", "A path every one of the layers has, as in setProperty."), ("value", "string", Value))),
        new("distributeLayers", "Gives three or more layers of one screen equal gaps along one axis; their common frame, sizes, order, IDs and links stay.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("axis", "string", "horizontal or vertical."), ("keyObject", "string?", KeyField))),
        new("spaceLayers", "Sets the gap between neighbouring layers of one screen along one axis; the first layer stays, the others follow it.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("axis", "string", "horizontal or vertical."), ("gap", "number", "Pixels between neighbours, 0 up to the canvas size."), ("keyObject", "string?", KeyField))),
        new("stepGaps", "Makes every gap between neighbouring layers of one screen larger or smaller by the same number of pixels; the first layer stays, layers that touch come no closer.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("axis", "string", "horizontal or vertical."), ("by", "number", "Pixels: more than 0 larger, less than 0 smaller."), ("keyObject", "string?", KeyField))),
        new("spaceEvenly", "Sets one gap on one axis for layers that stand in an even row, column or grid; the first layer stays. Unlike spaceLayers it keeps a grid a grid.", CommandEffect.Edit,
            Schema(("layers", "array", EvenField), ("axis", "string", "horizontal or vertical."), ("gap", "number", "Pixels, 0 up to the canvas size."), ("keyObject", "string?", KeyField))),
        new("moveInLayout", "Reorders layers that stand in an even row, column or grid: some of them go before or after another one, the rest make room, the gaps stay.", CommandEffect.Edit,
            Schema(("layers", "array", EvenField), ("moved", "array", "Keys of those to move."), ("target", "string", "The layer they go next to."), ("after", "boolean", "true: behind the target, false: before it."))),
        new("swapInLayout", "Swaps two layers of an even row, column or grid; the gaps stay.", CommandEffect.Edit,
            Schema(("layers", "array", EvenField), ("layer", "string", "One layer's key."), ("target", "string", "The other one's."))),
        new("resizeInLayout", "Resizes layers of an even row, column or grid: one of them gets the rect, the others in resized grow or shrink as many times, the rest make room, the gaps stay.", CommandEffect.Edit,
            Schema(("layers", "array", EvenField), ("resized", "array", "Keys of those to resize."), ("layer", "string", "The one of them that gets the rect. Same x and y: what stands before it stays."), ("x", "number", "Its left side."), ("y", "number", "Its top."), ("width", "number", "Its width, 1 or more."), ("height", "number", "Its height, 1 or more."))),
        new("duplicateInLayout", "Copies layers of an even row, column or grid; each copy stands right after its original, the rest make room. Result: keys of the copies.", CommandEffect.Edit,
            Schema(("layers", "array", EvenField), ("copied", "array", "Keys of those to copy."))),
        new("deleteFromLayout", "Deletes layers of an even row, column or grid together with the links that start at them; the rest close up.", CommandEffect.Delete,
            Schema(("layers", "array", EvenField), ("deleted", "array", "Keys of those to delete."))),
        new("moveLayersToScreen", "Moves several layers of one screen to the front of another, keeping keys, IDs and links.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField), ("screen", "string", "The target page or popup key."))),
        new("duplicateLayers", "Copies several layers of one screen as duplicateLayer does. Result: keys, in the order of layers.", CommandEffect.Edit,
            Schema(("layers", "array", LayersField))),
        new("deleteLayers", "Deletes several layers of one screen together with the links that start at them.", CommandEffect.Delete,
            Schema(("layers", "array", LayersField))),
        new("addLink", "Adds an action to a button: go to a page, show or hide a popup. An action that exists is not added twice. Result: key.", CommandEffect.Edit,
            Schema(("source", "string", "The button's key."), ("event", "string", "press or release."),
                ("action", "string", "navigate (target: page), showPopup or hidePopup (target: popup)."),
                ("target", "string", "The page or popup key."))),
        new("editLink", "Changes when a link runs and what it does; its button and target stay.", CommandEffect.Edit,
            Schema(("link", "string", "The link's key."), ("event", "string", "press or release."),
                ("action", "string", "navigate for a page; showPopup or hidePopup for a popup."))),
        new("placeScreen", "Puts a page or popup on the editor's canvas; it is only for the work in the editor. The others stay. Where it would run into another screen it stands beside it.", CommandEffect.Edit,
            Schema(("screen", "string", "The page or popup key."), ("x", "integer", "Left side on the editor's canvas, in pixels."), ("y", "integer", "Its top."))),
        new("arrangeScreens", "Lays all screens out on the editor's canvas by their links: the start page on the left, then the pages it leads to, popups under the page that opens them.", CommandEffect.Edit,
            Schema()),
        new("retargetLink", "Leads a link to another page or popup; its key, button and event stay. A page is opened, a popup shown (or still hidden, if the link hid one).", CommandEffect.Edit,
            Schema(("link", "string", "The link's key."), ("target", "string", "The page or popup key."))),
        new("removeLink", "Removes one link by its key.", CommandEffect.Delete,
            Schema(("link", "string", "The link's key."))),
    ];

    public static CommandInfo? Find(string name) => Operations.FirstOrDefault(op => op.Name == name);

    // Runs the operations in order on a copy: all of them apply or none. "$N" in a string field means the key
    // operation N returned, so one batch can add a page and link a button to it. In a list of layers it stands for all
    // the keys that operation returned.
    public static (Document Document, JsonArray Results) ApplyAll(Document document, JsonArray operations)
    {
        if (operations.Count == 0) throw new InvalidOperationException("No operations.");
        var results = new JsonArray();
        for (int i = 0; i < operations.Count; i++)
        {
            try
            {
                if (operations[i] is not JsonObject op) throw new InvalidOperationException("Expected an object.");
                (document, var result) = Apply(document, Resolve(op, results));
                results.Add(result);
            }
            catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or OverflowException or FormatException)
            {
                throw new InvalidOperationException($"Operation {i}: {ex.Message} Nothing was changed.", ex);
            }
        }
        return (document, results);
    }

    public static (Document Document, JsonObject Result) Apply(Document document, JsonObject op)
    {
        string name = op["op"] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>()
            : throw new InvalidOperationException("Missing \"op\".");
        var info = Find(name) ?? throw new InvalidOperationException(
            $"Unknown op '{name}'. Known: {string.Join(", ", Operations.Select(o => o.Name))}.");
        var fields = info.Parameters["properties"]!.AsObject();
        foreach (var (field, _) in op)
            if (field != "op" && !fields.ContainsKey(field)) throw new InvalidOperationException($"{name}: unknown field '{field}'.");

        JsonObject Done(string? key = null) => key is null ? new() { ["op"] = name } : new() { ["op"] = name, ["key"] = key };
        switch (name)
        {
            case "addPage":
                var page = document.AddPage(Text(op, "name"));
                return (page.Document, Done(page.Key));
            case "addPopup":
                var popup = document.AddPopup(Text(op, "name"));
                return (popup.Document, Done(popup.Key));
            case "duplicateScreen":
                var twin = document.DuplicateScreen(Text(op, "screen"));
                return (twin.Document, Done(twin.Key));
            case "reorderScreen":
                return (document.ReorderScreen(Text(op, "screen"), Number(op, "index")), Done());
            case "deleteScreen":
                var deleted = document.DeleteScreen(Text(op, "screen"));
                var went = Done();
                went["links"] = deleted.Links;
                return (deleted.Document, went);
            case "setStartPage":
                return (document.WithStartPage(Text(op, "page")), Done());
            case var special when special == ProjectSetup.Current.Special?.Operation:
                return (document.WithSpecialScreen(Flag(op, "enabled")), Done());
            case "setPreset":
                return (document.WithPreset(Text(op, "profile")), Done());
            case "setCanvasSize":
                return (document.WithCanvasSize(new(Number(op, "width"), Number(op, "height"))), Done());
            case "setScreenProperty":
                return (document.WithProperty(Text(op, "screen"), Field(op), Text(op, "value"), screen: true), Done());
            case "addControl":
                var control = document.AddLayer(Text(op, "screen"), Text(op, "kind"), Frame(op));
                return (control.Document, Done(control.Key));
            case "setProperty":
                return (document.WithProperty(Text(op, "layer"), Field(op), Text(op, "value")), Done());
            case "setText":
                return (document.WithText(Text(op, "layer"), "normal", Text(op, "text")), Done());
            case "setRect":
                return (document.WithRect(Text(op, "layer"), Frame(op)), Done());
            case "moveLayer":
                return (document.MoveLayer(Text(op, "layer"), Length(op, "dx"), Length(op, "dy")), Done());
            case "placeLayer":
            {
                string key = Text(op, "layer");
                var rect = Rect(document, key);
                return (document.MoveLayer(key, Length(op, "x") - Pixels.Side(rect, 0), Length(op, "y") - Pixels.Side(rect, 1)), Done());
            }
            case "reorderLayer":
                return (document.ReorderLayer(Text(op, "layer"), Text(op, "target"), Flag(op, "above")), Done());
            case "moveLayerToScreen":
                return (document.MoveLayerToScreen(Text(op, "layer"), Text(op, "screen"), Number(op, "index")), Done());
            case "duplicateLayer":
                var copy = document.DuplicateLayer(Text(op, "layer"));
                return (copy.Document, Done(copy.Key));
            case "deleteLayer":
                return (document.DeleteLayer(Text(op, "layer")), Done());
            case "moveLayers":
                return (document.MoveLayers(Texts(op, "layers"), Length(op, "dx"), Length(op, "dy")), Done());
            case "stepLayers":
                return (document.StepLayers(Texts(op, "layers"), Flag(op, "forward")), Done());
            case "stackLayers":
                return (document.StackLayers(Texts(op, "layers"), Flag(op, "front")), Done());
            case "reorderLayers":
                return (document.ReorderLayers(Texts(op, "layers"), Text(op, "target"), Flag(op, "above")), Done());
            case "lockLayers":
                return (document.LockLayers(Texts(op, "layers"), Flag(op, "locked")), Done());
            case "hideLayers":
                return (document.HideLayers(Texts(op, "layers"), Flag(op, "hidden")), Done());
            case "groupLayers":
                return (document.GroupLayers(Texts(op, "layers")), Done());
            case "nameGroup":
                return (document.NameGroup(Texts(op, "layers"), Text(op, "name")), Done());
            case "ungroupLayers":
                return (document.UngroupLayers(Texts(op, "layers")), Done());
            case "copyLayersToScreens":
                var spread = document.PasteLayers(document.TakeLayers(Texts(op, "layers"), ""), Texts(op, "screens"), home: true);
                var placed = Done();
                placed["keys"] = new JsonArray([.. spread.Keys.Select(key => (JsonNode?)key)]);
                return (spread.Document, placed);
            case "alignLayers":
                return (document.AlignLayers(Texts(op, "layers"), Align(op), keyObject: KeyOf(op)), Done());
            case "alignLayersToScreen":
                return (document.AlignLayers(Texts(op, "layers"), Align(op), toScreen: true), Done());
            case "matchLayers":
                return (document.MatchLayers(Texts(op, "layers"), Text(op, "like"), Text(op, "axis") == "both" ? null : Axis(op)), Done());
            case "scaleLayers":
                return (document.ScaleLayers(Texts(op, "layers"), new(Length(op, "x"), Length(op, "y"), Length(op, "width"), Length(op, "height"))), Done());
            case "turnLayers":
                return (document.TurnLayers(Texts(op, "layers"), Text(op, "turn") switch
                {
                    "right" => LayerTurn.Right,
                    "flipHorizontal" => LayerTurn.FlipHorizontal,
                    "flipVertical" => LayerTurn.FlipVertical,
                    var other => throw new InvalidOperationException($"Unknown turn '{other}': right, flipHorizontal or flipVertical.")
                }), Done());
            case "tidyLayers":
                return (document.TidyLayers(Texts(op, "layers"), Text(op, "shape") switch
                {
                    "row" => TidyShape.Row,
                    "column" => TidyShape.Column,
                    "grid" => TidyShape.Grid,
                    var other => throw new InvalidOperationException($"Unknown shape '{other}': row, column or grid.")
                }), Done());
            case "copyLook":
                return (document.WithLook(Texts(op, "layers"), document.LookOf(Text(op, "from"))), Done());
            case "setProperties":
                return (document.WithProperties(Texts(op, "layers"), Field(op), Text(op, "value")), Done());
            case "distributeLayers":
                return (document.SpaceLayers(Texts(op, "layers"), Axis(op), keyObject: KeyOf(op)), Done());
            case "spaceLayers":
                return (document.SpaceLayers(Texts(op, "layers"), Axis(op), Length(op, "gap"), KeyOf(op)), Done());
            case "stepGaps":
                return (document.StepGaps(Texts(op, "layers"), Axis(op), Length(op, "by"), KeyOf(op)), Done());
            case "spaceEvenly":
                return (document.SpaceEvenly(Texts(op, "layers"), Axis(op), Length(op, "gap"), KeyOf(op)), Done());
            case "moveInLayout":
                return (document.MoveInLayout(Texts(op, "layers"), Texts(op, "moved"), Text(op, "target"), Flag(op, "after")), Done());
            case "swapInLayout":
                return (document.SwapInLayout(Texts(op, "layers"), Text(op, "layer"), Text(op, "target")), Done());
            case "resizeInLayout":
                return (document.ResizeInLayout(Texts(op, "layers"), Texts(op, "resized"), Text(op, "layer"), new(Length(op, "x"), Length(op, "y"), Length(op, "width"), Length(op, "height"))), Done());
            case "duplicateInLayout":
                var doubled = document.DuplicateInLayout(Texts(op, "layers"), Texts(op, "copied"));
                var made = Done();
                made["keys"] = new JsonArray([.. doubled.Keys.Select(key => (JsonNode?)key)]);
                return (doubled.Document, made);
            case "deleteFromLayout":
                return (document.DeleteFromLayout(Texts(op, "layers"), Texts(op, "deleted")), Done());
            case "moveLayersToScreen":
                return (document.MoveLayersToScreen(Texts(op, "layers"), Text(op, "screen")), Done());
            case "duplicateLayers":
                var copies = document.DuplicateLayers(Texts(op, "layers"));
                var result = Done();
                result["keys"] = new JsonArray([.. copies.Keys.Select(key => (JsonNode?)key)]);
                return (copies.Document, result);
            case "deleteLayers":
                return (document.DeleteLayers(Texts(op, "layers")), Done());
            case "addLink":
                var added = document.AddLink(Text(op, "source"), Event(op), Action(op), Text(op, "target"));
                return (added.Document, Done(added.Key));
            case "editLink":
                return (document.EditLink(Text(op, "link"), Event(op), Action(op)), Done());
            case "placeScreen":
                return (document.PlaceScreen(Text(op, "screen"), Number(op, "x"), Number(op, "y")), Done());
            case "arrangeScreens":
                return (document.ArrangeScreens(), Done());
            case "retargetLink":
                return (document.RetargetLink(Text(op, "link"), Text(op, "target")), Done());
            default: // removeLink
                return (document.RemoveLink(Text(op, "link")), Done());
        }
    }

    // ---------- Reading ----------

    // What an agent reads before editing: screens with their layers, links and problems, keys first.
    public static JsonObject Overview(Document document)
    {
        var data = document.Snapshot();
        bool interactive = document.Behavior is not null;
        var screens = new JsonArray();
        foreach (var (screen, kind) in Screens(data))
        {
            var page = screen["page"]!;
            var layers = new JsonArray();
            foreach (var layer in screen["layers"]!.AsArray())
            {
                var item = new JsonObject
                {
                    ["key"] = layer!["key"]?.DeepClone(), ["kind"] = layer["kind"]?.DeepClone(),
                    ["name"] = layer["name"]?.DeepClone(), ["rect"] = layer["rect"]?.DeepClone()
                };
                if (layer[Integrations.Field] is { } kept) item[Integrations.Field] = kept.DeepClone();
                foreach (string flag in new[] { DocumentRules.Locked, DocumentRules.Hidden }) if (DocumentRules.Is(layer, flag)) item[flag] = true;
                if (DocumentRules.GroupOf(layer) is { } group) item["group"] = group;
                if (DocumentRules.GroupNameOf(layer) is { } called) item["groupName"] = called;
                layers.Add(item);
            }
            var shown = new JsonObject { ["key"] = page["key"]?.DeepClone(), ["name"] = page["name"]?.DeepClone(), ["kind"] = kind };
            if (page[Integrations.Field] is { } own) shown[Integrations.Field] = own.DeepClone();
            shown["layers"] = layers;
            screens.Add(shown);
        }
        var result = new JsonObject
        {
            ["name"] = data["name"]?.DeepClone(), ["profile"] = document.Preset,
            ["size"] = new JsonObject { ["width"] = document.Size.Width, ["height"] = document.Size.Height },
            ["schema"] = Document.Schema,
            ["startPage"] = interactive ? document.Behavior!.StartPage : screens[0]!["key"]!.DeepClone(),
            ["screens"] = screens,
            ["links"] = interactive ? BehaviorGraph.Encode(document.Behavior!.Links) : new JsonArray(),
            ["issues"] = Check(document)
        };
        if (interactive && SpecialField(data) is { } field) result[field] = SpecialOn(data);
        return result;
    }

    // One layer with all its fields: states, colours, text.
    public static JsonObject Layer(Document document, string key)
    {
        foreach (var (screen, _) in Screens(document.Snapshot()))
            foreach (var layer in screen["layers"]!.AsArray())
                if (layer?["key"]?.GetValue<string>() == key)
                    return new JsonObject { ["screen"] = screen["page"]!["key"]!.DeepClone(), ["layer"] = layer.DeepClone() };
        throw new InvalidOperationException($"Unknown layer '{key}'.");
    }

    // What needs fixing before Try or export, tied to a key and a field. Export runs its own full check.
    public static JsonArray Check(Document document)
    {
        var issues = new JsonArray();
        foreach (var issue in document.Behavior?.Issues ?? [])
            issues.Add(new JsonObject
            {
                ["severity"] = "error", ["link"] = issue.LinkKey, ["field"] = issue.Field,
                ["message"] = $"Link '{issue.LinkKey}': {issue.Field} '{issue.MissingOrInvalidKey}' is missing or of the wrong kind. Try is blocked."
            });
        if (document.Behavior is null)
            issues.Add(new JsonObject
            {
                ["severity"] = "info",
                ["message"] = $"Single-screen document: pages, the start page, {(document.SpecialName is { } special ? $"the {special} " : "")}and links need a document with pages."
            });
        foreach (var (screen, _) in Screens(document.Snapshot()))
            foreach (var layer in screen["layers"]!.AsArray())
            {
                if (layer?["rect"] is not JsonArray { Count: 4 } r) continue;
                // Hundredths of a pixel are allowed
                if (r.Select(LayerView.Number).ToArray() is [{ } x, { } y, { } w, { } h] && LayerGeometry.Outside(new(x, y, w, h), document.Size))
                    issues.Add(new JsonObject
                    {
                        ["severity"] = "warning", ["layer"] = layer["key"]!.DeepClone(), ["field"] = "rect",
                        ["message"] = $"Layer '{layer["key"]}' goes outside the {document.Size.Width} × {document.Size.Height} canvas."
                    });
            }
        foreach (var (screen, problem) in document.Flow().Problems)
            issues.Add(new JsonObject
            {
                ["severity"] = "warning", ["screen"] = screen, ["field"] = "links",
                ["message"] = problem == FlowProblem.NoWayIn ? $"No link leads to screen '{screen}' from the start page." : $"There is no way on from screen '{screen}': no button leaves or closes it."
            });
        foreach (var wrong in document.WrongNumbers())
            issues.Add(new JsonObject
            {
                ["severity"] = "warning", [wrong.Layer is null ? "screen" : "layer"] = wrong.Layer ?? wrong.Screen, ["field"] = wrong.Path,
                ["message"] = $"{(wrong.Layer is null ? "Screen" : "Layer")} '{wrong.Layer ?? wrong.Screen}': {wrong.Label} {wrong.Value} {(wrong.Taken ? "is used more than once" : "is not a number it can have")}. Nothing changes it by itself: a person decides."
            });
        return issues;
    }

    // What a batch changes, for a dry run and for the answer after it applied: layers added, removed, moved,
    // changed; screens; links; start page. Keys, not positions in arrays, tell old from new.
    public static JsonArray Describe(Document before, Document after)
    {
        var changes = new JsonArray();
        var a = before.Snapshot();
        var b = after.Snapshot();
        var oldLayers = Layers(a);
        var newLayers = Layers(b);
        var oldScreens = Screens(a).ToDictionary(s => s.Screen["page"]!["key"]!.GetValue<string>(), s => s.Screen);
        var newScreens = Screens(b).ToDictionary(s => s.Screen["page"]!["key"]!.GetValue<string>(), s => s.Screen);

        foreach (var (key, screen) in newScreens.Where(s => !oldScreens.ContainsKey(s.Key)))
            changes.Add(Change("screenAdded", key, $"Screen '{screen["page"]!["name"]}' added."));
        foreach (var (key, _) in oldScreens.Where(s => !newScreens.ContainsKey(s.Key)))
            changes.Add(Change("screenRemoved", key, $"Screen '{key}' removed."));
        if (!newScreens.Keys.Where(oldScreens.ContainsKey).SequenceEqual(oldScreens.Keys.Where(newScreens.ContainsKey)))
            changes.Add(Change("screensReordered", "", $"The screens are now in this order: {string.Join(", ", newScreens.Keys)}."));
        foreach (var (key, (screen, layer)) in newLayers)
        {
            if (!oldLayers.TryGetValue(key, out var old))
            {
                changes.Add(Change("layerAdded", key, $"Layer '{key}' added on '{screen}' at {layer["rect"]?.ToJsonString()}.", (Integrations.Field, layer[Integrations.Field])));
                continue;
            }
            if (old.Screen != screen) changes.Add(Change("layerMovedToScreen", key, $"Layer '{key}' moved from '{old.Screen}' to '{screen}'."));
            if (!JsonNode.DeepEquals(old.Layer["rect"], layer["rect"]))
                changes.Add(Change("layerMoved", key, $"Layer '{key}' rect {old.Layer["rect"]?.ToJsonString()} → {layer["rect"]?.ToJsonString()}."));
            var rest = layer.DeepClone().AsObject();
            var oldRest = old.Layer.DeepClone().AsObject();
            rest.Remove("rect");
            oldRest.Remove("rect");
            if (!JsonNode.DeepEquals(rest, oldRest)) changes.Add(Change("layerChanged", key, $"Layer '{key}' properties changed."));
        }
        foreach (var key in oldLayers.Keys.Where(k => !newLayers.ContainsKey(k)))
            changes.Add(Change("layerRemoved", key, $"Layer '{key}' removed."));
        foreach (var (key, screen) in newScreens.Where(s => oldScreens.ContainsKey(s.Key)))
        {
            static IEnumerable<string?> Order(JsonObject s) => s["layers"]!.AsArray().Select(l => l?["key"]?.GetValue<string>());
            var common = Order(oldScreens[key]).Where(k => Order(screen).Contains(k));
            if (!common.SequenceEqual(Order(screen).Where(k => Order(oldScreens[key]).Contains(k))))
                changes.Add(Change("layersReordered", key, $"Layer order on '{key}' changed."));
        }

        var oldLinks = (a["links"] as JsonArray ?? new JsonArray()).ToDictionary(l => l!["key"]!.GetValue<string>(), l => l!);
        var newLinks = (b["links"] as JsonArray ?? new JsonArray()).ToDictionary(l => l!["key"]!.GetValue<string>(), l => l!);
        foreach (var (key, link) in newLinks.Where(l => !oldLinks.ContainsKey(l.Key)))
            changes.Add(Change("linkAdded", key, $"Link '{key}': {link["source"]} {link["event"]} → {link["action"]} {link["target"]}."));
        foreach (var (key, link) in newLinks.Where(l => oldLinks.TryGetValue(l.Key, out var old) && !JsonNode.DeepEquals(old, l.Value)))
            changes.Add(Change("linkChanged", key, $"Link '{key}': {link["source"]} {link["event"]} → {link["action"]} {link["target"]}."));
        foreach (var key in oldLinks.Keys.Where(k => !newLinks.ContainsKey(k)))
            changes.Add(Change("linkRemoved", key, $"Link '{key}' removed."));
        // Told of screens that were put somewhere; in the row of a map never touched a new page shifts the popups by itself
        var oldPlaces = before.ScreenPlaces();
        foreach (var (key, screen) in newScreens)
            if (Document.PlaceOf(screen["page"]) is { } place && oldPlaces.TryGetValue(key, out var was) && was != place)
                changes.Add(Change("screenMoved", key, $"Screen '{key}' stands at [{place.X},{place.Y}] on the canvas."));
        if (!JsonNode.DeepEquals(a["startPage"], b["startPage"]))
            changes.Add(Change("startPage", b["startPage"]?.GetValue<string>() ?? "", $"Start page is now '{b["startPage"]}'."));
        if (SpecialOn(a) != SpecialOn(b)) changes.Add(Change(SpecialField(a) ?? SpecialField(b)!, DocumentRules.Special, $"{after.SpecialName ?? before.SpecialName} {(SpecialOn(b) ? "on" : "off")}."));
        return changes;
    }

    // ---------- Helpers ----------

    private static JsonObject Change(string kind, string key, string message, params (string Name, JsonNode? Value)[] extra)
    {
        var change = new JsonObject { ["change"] = kind, ["key"] = key, ["message"] = message };
        foreach (var (name, value) in extra)
            if (value is not null) change[name] = value.DeepClone();
        return change;
    }

    // What the special screen is called here: null where there is none and the program makes none
    private static string? SpecialField(JsonObject data) => ProjectSetup.Current.Special?.Field ?? (data.ContainsKey(DocumentRules.Special) ? "specialScreen" : null);

    private static bool SpecialOn(JsonObject data) => data[DocumentRules.Special]?["enabled"]?.GetValue<bool>() == true;

    private static IEnumerable<(JsonObject Screen, string Kind)> Screens(JsonObject data)
    {
        if (!data.ContainsKey("pages"))
        {
            yield return (data, "page");
            yield break;
        }
        foreach (var page in data["pages"]!.AsArray()) yield return (page!.AsObject(), "page");
        foreach (var popup in data["popups"]!.AsArray()) yield return (popup!.AsObject(), "popup");
        if (data[DocumentRules.Special] is JsonObject special) yield return (special, DocumentRules.Special);
    }

    private static Dictionary<string, (string Screen, JsonObject Layer)> Layers(JsonObject data) =>
        Screens(data).SelectMany(s => s.Screen["layers"]!.AsArray().Select(l =>
                (Key: l!["key"]!.GetValue<string>(), Screen: s.Screen["page"]!["key"]!.GetValue<string>(), Layer: l.AsObject())))
            .ToDictionary(x => x.Key, x => (x.Screen, x.Layer), StringComparer.Ordinal);

    private static JsonArray Rect(Document document, string key) =>
        Layer(document, key)["layer"]!["rect"] as JsonArray is { Count: 4 } rect
            ? rect
            : throw new InvalidOperationException($"Layer '{key}' has no rect.");

    private static PixelRect Frame(JsonObject op) => new(Length(op, "x"), Length(op, "y"), Length(op, "width"), Length(op, "height"));

    private static ControlEvent Event(JsonObject op) => Text(op, "event") switch
    {
        "press" => ControlEvent.Press,
        "release" => ControlEvent.Release,
        var other => throw new InvalidOperationException($"Unknown event '{other}': press or release.")
    };

    private static LinkAction Action(JsonObject op) => Text(op, "action") switch
    {
        "navigate" => LinkAction.Navigate,
        "showPopup" => LinkAction.ShowPopup,
        "hidePopup" => LinkAction.HidePopup,
        var other => throw new InvalidOperationException($"Unknown action '{other}': navigate, showPopup or hidePopup.")
    };

    private static LayerAlign Align(JsonObject op) => Text(op, "align") switch
    {
        "left" => LayerAlign.Left,
        "horizontalCenter" => LayerAlign.HorizontalCenter,
        "right" => LayerAlign.Right,
        "top" => LayerAlign.Top,
        "verticalCenter" => LayerAlign.VerticalCenter,
        "bottom" => LayerAlign.Bottom,
        var other => throw new InvalidOperationException($"Unknown alignment '{other}': left, horizontalCenter, right, top, verticalCenter or bottom.")
    };

    private static LayerAxis Axis(JsonObject op) => Text(op, "axis") switch
    {
        "horizontal" => LayerAxis.Horizontal,
        "vertical" => LayerAxis.Vertical,
        var other => throw new InvalidOperationException($"Unknown axis '{other}': horizontal or vertical.")
    };

    private static JsonObject Resolve(JsonObject op, JsonArray results)
    {
        var resolved = op.DeepClone().AsObject();
        foreach (var (field, value) in op)
        {
            if (field is "op" or "value") continue;  // a value is the project's own text and may start with $
            if (Reference(value) is { } one)
                resolved[field] = Result(one)?["key"]?.DeepClone() ?? throw Missing(one);
            else if (value is JsonArray list && list.Any(item => Reference(item) is not null))
                resolved[field] = new JsonArray([.. list.SelectMany(item => Reference(item) is not { } many ? [item?.DeepClone()]
                    : Result(many)?["keys"] is JsonArray keys ? keys.Select(key => key?.DeepClone())
                    : [Result(many)?["key"]?.DeepClone() ?? throw Missing(many)])]);
        }
        return resolved;

        static string? Reference(JsonNode? value) => value is JsonValue v && v.GetValueKind() == JsonValueKind.String &&
            v.GetValue<string>() is ['$', ..] text ? text : null;
        JsonNode? Result(string text) => int.TryParse(text.AsSpan(1), out int n) && n >= 0 && n < results.Count ? results[n] : null;
        static InvalidOperationException Missing(string text) => new($"'{text}' must name an earlier operation that returned a key.");
    }

    // A person may set a number of an integration by hand; an agent never does (docs/research/agents, decision 7)
    private static string Field(JsonObject op) => Text(op, "field") is var field && (!Integrations.IsOwn(field) || Integrations.MaySet(field, agent: true)) ? field
        : throw new InvalidOperationException(Integrations.GivenByProgram);

    private static string? KeyOf(JsonObject op) => op.ContainsKey("keyObject") ? Text(op, "keyObject") : null;

    private static string Text(JsonObject op, string field) =>
        op[field] is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>()
            : throw new InvalidOperationException($"\"{field}\" must be a string.");

    private static List<string> Texts(JsonObject op, string field) =>
        op[field] is JsonArray { Count: > 0 } list && list.All(item => item?.GetValueKind() == JsonValueKind.String)
            ? [.. list.Select(item => item!.GetValue<string>())]
            : throw new InvalidOperationException($"\"{field}\" must be a list of keys.");

    private static int Number(JsonObject op, string field) =>
        op[field] is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue(out int n) ? n
            : op[field] is JsonValue d && d.GetValueKind() == JsonValueKind.Number && d.TryGetValue(out double x) && x == Math.Floor(x) && x is >= int.MinValue and <= int.MaxValue ? (int)x
            : throw new InvalidOperationException($"\"{field}\" must be a whole number.");

    // Of a layer: parts of a pixel are rounded to hundredths
    private static double Length(JsonObject op, string field) =>
        op[field] is JsonValue v && v.GetValueKind() == JsonValueKind.Number && Pixels.TryRead(v, out double n) ? n
            : throw new InvalidOperationException($"\"{field}\" must be a number of pixels.");

    private static bool Flag(JsonObject op, string field) =>
        op[field]?.GetValueKind() is JsonValueKind.True or JsonValueKind.False ? op[field]!.GetValue<bool>()
            : throw new InvalidOperationException($"\"{field}\" must be true or false.");

    // A type with "?": the field may be left out
    private static JsonObject Schema(params (string Name, string Type, string Description)[] fields)
    {
        var properties = new JsonObject();
        foreach (var (name, type, description) in fields)
        {
            var property = new JsonObject { ["type"] = type.TrimEnd('?'), ["description"] = description };
            if (type == "array")
            {
                property["items"] = new JsonObject { ["type"] = "string" };
                property["minItems"] = 1;
            }
            properties[name] = property;
        }
        return new JsonObject
        {
            ["type"] = "object", ["properties"] = properties,
            ["required"] = new JsonArray(fields.Where(f => !f.Type.EndsWith('?')).Select(f => (JsonNode?)f.Name).ToArray()),
            ["additionalProperties"] = false
        };
    }
}

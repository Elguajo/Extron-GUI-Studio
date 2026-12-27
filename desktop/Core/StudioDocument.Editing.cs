using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

public sealed partial class StudioDocument
{
    public LayerCopy AddLayer(string screenKey, string kind, PixelRect rect)
    {
        if (rect.Width < 1 || rect.Height < 1) throw new InvalidOperationException("A control needs a positive size.");
        var control = ControlCatalog.Get(kind);
        var draft = new Draft(this);
        var target = draft.Screen(screenKey);
        var (keys, objects, controls) = Identities(draft.Screens);
        ReserveLinkEnds(keys);
        foreach (var link in Behavior?.Links ?? []) keys.Add(link.Key);
        int n = Enumerable.Range(1, int.MaxValue - 1).First(n => !keys.Contains($"{kind}-{n}"));
        string key = $"{kind}-{n}";
        string title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(kind);
        var layer = new JsonObject
        {
            ["key"] = key, ["kind"] = kind, ["name"] = $"{title} {n}",
            ["objectId"] = FirstAvailable(objects, "Object ID"),
            ["controlId"] = control.NeedsControlId ? JsonValue.Create(FirstAvailable(controls, "Control ID")) : null,
            ["rect"] = new JsonArray(rect.X, rect.Y, rect.Width, rect.Height)
        };
        control.Fill(layer, title, target.Page["background"]?.GetValue<string>());
        target.Insert(target.Layers.Count, layer);
        return new(new StudioDocument(draft), key);
    }

    // One action more for a button. The same source, event, action and target again is the link that is there already.
    // Loading keeps a link whose end went missing, for repair; a new link needs both ends.
    public LinkAdded AddLink(string source, ControlEvent trigger, StudioAction action, string target)
    {
        var graph = Behavior ?? throw new InvalidOperationException($"{nameof(AddLink)} needs a Studio/2 document.");
        if (graph.FindEquivalentLink(source, trigger, action, target) is { } same)
            return new(this, same.Key);
        var (taken, _, _) = Identities(new Draft(this).Screens);
        foreach (var link in graph.Links) taken.Add(link.Key);
        string key = Enumerable.Range(1, int.MaxValue - 1).Select(n => $"link-{n}").First(k => !taken.Contains(k));
        var updated = WithLinks([.. graph.Links, new VisualLink(key, source, trigger, action, target)]);
        if (updated.Behavior!.Issues.FirstOrDefault(issue => issue.LinkKey == key) is { } broken) throw Unfit(broken, action);
        return new(updated, key);
    }

    // When the button runs the link and what it does; its ends stay. A new action must fit the target. A link that
    // lost an end may still change its event: it keeps waiting for repair.
    public StudioDocument EditLink(string key, ControlEvent trigger, StudioAction action)
    {
        var link = Link(key);
        // Keep both distinct actions and their keys when the requested edit would duplicate another link.
        if (Behavior!.FindEquivalentLink(link.Source, trigger, action, link.Target, key) is not null) return this;
        var updated = WithLinks(Behavior!.Links.Select(l => l == link ? l with { Event = trigger, Action = action } : l));
        if (link.Action != action && updated.Behavior!.Issues.FirstOrDefault(issue => issue.LinkKey == key && issue.Field == "target") is { } broken)
            throw Unfit(broken, action);
        return updated;
    }

    // The arrow's end moves to another page or popup (05-017); the key, the button and the event stay. The action
    // follows the target: a page is opened, a popup shown, unless the link was hiding one. It also repairs a lost target.
    public StudioDocument RetargetLink(string key, string target)
    {
        var link = Link(key);
        bool Holds(string kind) => frame[kind]!.AsArray().Any(screen => screen!["page"]!["key"]!.GetValue<string>() == target);
        var action = Holds("pages") ? StudioAction.Navigate
            : !Holds("popups") ? throw new InvalidOperationException($"'{target}' is not a page or popup.")
            : link.Action == StudioAction.HidePopup ? StudioAction.HidePopup : StudioAction.ShowPopup;
        if (link.Target == target || Behavior!.FindEquivalentLink(link.Source, link.Event, action, target, key) is not null) return this;
        return WithLinks(Behavior.Links.Select(l => l == link ? l with { Action = action, Target = target } : l));
    }

    public StudioDocument RemoveLink(string key)
    {
        var link = Link(key);
        return WithLinks(Behavior!.Links.Where(l => l != link));
    }

    private VisualLink Link(string key) => (Behavior ?? throw new InvalidOperationException("Links need a Studio/2 document."))
        .Links.FirstOrDefault(link => link.Key == key) ?? throw new InvalidOperationException($"Unknown link '{key}'.");

    private static InvalidOperationException Unfit(LinkIssue issue, StudioAction action) => new(issue.Field == "source"
        ? $"'{issue.MissingOrInvalidKey}' is not a button."
        : $"'{issue.MissingOrInvalidKey}' is not a {(action == StudioAction.Navigate ? "page" : "popup")}.");

    private static int FirstAvailable(HashSet<int> used, string field) => Enumerable.Range(1, 65535).FirstOrDefault(n => !used.Contains(n)) is int id && id > 0
        ? id : throw new InvalidOperationException($"No free {field} in 1–65535.");

    // The inspector edits known fields of a layer or screen, preserving keys and unrelated native data.
    public StudioDocument WithProperty(string key, string field, string value, bool screen = false)
    {
        var draft = new Draft(this);
        SetProperty(draft, key, field, value, screen);
        return new StudioDocument(draft);
    }

    // The same value for several layers of one screen (05-037): every layer takes it or none does
    public StudioDocument WithProperties(IReadOnlyCollection<string> layerKeys, string field, string value)
    {
        var draft = new Draft(this);
        _ = FindGroup(draft.Screens, layerKeys);
        foreach (string key in layerKeys) SetProperty(draft, key, field, value, screen: false);
        return new StudioDocument(draft);
    }

    // Locked: the layer keeps its place and size, and the canvas passes over it (05-071). Its look, name and place in the
    // stack stay open, as in Figma.
    public StudioDocument LockLayers(IReadOnlyCollection<string> layerKeys, bool locked) => WithFlag(layerKeys, StudioRules.Locked, locked);

    // Hidden: neither drawn nor pressed in the editor. The GDL has it as any other layer
    public StudioDocument HideLayers(IReadOnlyCollection<string> layerKeys, bool hidden) => WithFlag(layerKeys, StudioRules.Hidden, hidden);

    private StudioDocument WithFlag(IReadOnlyCollection<string> layerKeys, string flag, bool on)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        if (indexes.All(index => StudioRules.Is(owner.Layers[index], flag) == on)) return this;
        foreach (int index in indexes)
            if (on) owner.Edit(index)[flag] = true; else owner.Edit(index).Remove(flag);
        return new StudioDocument(draft);
    }

    private static void RequireUnlocked(JsonNode layer)
    {
        if (StudioRules.Is(layer, StudioRules.Locked)) throw new InvalidOperationException($"Layer '{layer["name"]}' is locked. Unlock it to move or resize it.");
    }

    // What a panel gets: every layer, without the marks only the editor uses. A hidden layer is shown there (the owner's
    // decision of 25.12.2026): hiding is for the work on the canvas.
    public StudioDocument ForPanel()
    {
        static bool Marked(JsonObject layer) => layer.ContainsKey(StudioRules.Locked) || layer.ContainsKey(StudioRules.Hidden) || layer.ContainsKey(StudioRules.Group);
        if (!layers.Any(list => list.Any(Marked)) && !ScreensOf(frame).Any(screen => screen["page"]!.AsObject().ContainsKey(StudioRules.Place))) return this;
        var draft = new Draft(this);
        foreach (var screen in draft.Screens)
            if (screen.Page.ContainsKey(StudioRules.Place)) screen.EditPage().Remove(StudioRules.Place);
        foreach (var screen in draft.Screens)
            for (int i = 0; i < screen.Layers.Count; i++)
                if (Marked(screen.Layers[i]))
                {
                    var layer = screen.Edit(i);
                    layer.Remove(StudioRules.Locked);
                    layer.Remove(StudioRules.Hidden);
                    layer.Remove(StudioRules.Group);
                }
        return new StudioDocument(draft);
    }

    // How a layer looks (05-058): font, colours, alignment of the text, corners and lines. Not its words, place, IDs or
    // range. Taken as it is now: a later change of the layer does not reach it, and it fits another project too.
    public LayerLook LookOf(string layerKey)
    {
        var (owner, index) = FindLayer(new Draft(this).Screens, layerKey);
        var layer = owner.Layers[index];
        var look = new JsonObject();
        foreach (string field in LookFields)
            if (layer[field] is { } value) look[field] = value.DeepClone();
        var states = new JsonObject();
        foreach (var (role, state) in layer["states"] as JsonObject ?? [])
            states[role] = new JsonObject(state!.AsObject().Where(field => field.Key is not ("name" or "text")).Select(field => KeyValuePair.Create(field.Key, field.Value?.DeepClone())));
        look["states"] = states;
        return new(layer["kind"]!.GetValue<string>(), look);
    }

    private static readonly string[] LookFields = ["font", "textColor", "textAlign", "fillColor", "native"];

    // Two layers' records of one kind that look the same (05-068), by what LookOf takes: the words, the place, the IDs and
    // the range may differ. Read from the records as they are, since the editor asks it of a whole screen at every selection.
    public static bool LookAlike(JsonObject one, JsonObject other)
    {
        return Same(one["kind"], other["kind"]) && LookFields.All(field => Same(one[field], other[field])) &&
            SameFields(one["states"] as JsonObject ?? [], other["states"] as JsonObject ?? [], (a, b) => a is JsonObject x && b is JsonObject y && SameFields(x, y, Same, "name", "text"));

        // A colour may be written in small letters by another program
        static bool Same(JsonNode? a, JsonNode? b) => (a, b) switch
        {
            (JsonObject x, JsonObject y) => SameFields(x, y, Same),
            (JsonValue x, JsonValue y) when x.TryGetValue(out string? s) && y.TryGetValue(out string? t) => string.Equals(s, t, StringComparison.OrdinalIgnoreCase),
            _ => JsonNode.DeepEquals(a, b)
        };
        static bool SameFields(JsonObject a, JsonObject b, Func<JsonNode?, JsonNode?, bool> same, params string[] but)
        {
            foreach (var (key, value) in a)
                if (!but.Contains(key) && !same(value, b[key])) return false;
            foreach (var (key, value) in b)
                if (!a.ContainsKey(key) && !but.Contains(key) && !same(null, value)) return false;
            return true;
        }
    }

    // The same number for layers that look alike, so that most of the others are told apart without comparing them.
    // It leaves out what LookAlike does: the order of the fields, null against a missing one and the size of the letters.
    internal static int LookHash(JsonObject layer)
    {
        int look = Of(layer["kind"]);
        foreach (string field in LookFields) look = HashCode.Combine(look, Of(layer[field]));
        foreach (var (role, state) in layer["states"] as JsonObject ?? [])
            if (state is JsonObject fields) look += HashCode.Combine(role, Fields(fields, "name", "text"));
        return look;

        static int Of(JsonNode? node) => node switch
        {
            null => 0,
            JsonObject fields => Fields(fields),
            JsonArray list => list.Count + 1,
            _ when node.GetValueKind() == JsonValueKind.String => StringComparer.OrdinalIgnoreCase.GetHashCode(node.GetValue<string>()),
            _ when node.GetValueKind() == JsonValueKind.Number => double.Parse(node.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture).GetHashCode(),
            _ => (int)node.GetValueKind()
        };
        static int Fields(JsonObject fields, params string[] but)
        {
            int all = 0;
            foreach (var (key, value) in fields)
                if (value is not null && !but.Contains(key)) all += HashCode.Combine(key, Of(value));
            return all;
        }
    }

    // A layer of the same kind takes the whole look, another one with a text only the font: the same field means
    // another thing there, a shape's fill is a slider's level. What takes nothing stays as it is.
    public StudioDocument WithLook(IReadOnlyCollection<string> layerKeys, LayerLook look)
    {
        var draft = new Draft(this);
        var (owner, indexes) = FindGroup(draft.Screens, layerKeys);
        bool changed = false;
        foreach (int index in indexes)
        {
            var before = owner.Layers[index];
            if (!look.Fits(before["kind"]?.GetValue<string>(), before.ContainsKey("font"))) continue;
            var layer = owner.Edit(index);
            if (layer["kind"]!.GetValue<string>() != look.Kind) { layer["font"] = look.Fields["font"]!.DeepClone(); changed |= !JsonNode.DeepEquals(before, layer); continue; }
            foreach (string field in LookFields) Put(layer, look.Fields, field);
            foreach (var (role, state) in layer["states"] as JsonObject ?? [])
            {
                if (look.Fields["states"]![role] is not JsonObject from) continue;
                var into = state!.AsObject();
                foreach (string field in from.Select(one => one.Key).Union(into.Select(one => one.Key)).Where(field => field is not ("name" or "text")).ToList()) Put(into, from, field);
            }
            changed |= !JsonNode.DeepEquals(before, layer);
        }
        return changed ? new StudioDocument(draft) : this;

        static void Put(JsonObject into, JsonObject from, string field)
        {
            if (from[field] is { } value) into[field] = value.DeepClone();
            else into.Remove(field);
        }
    }

    private static void SetProperty(Draft draft, string key, string field, string value, bool screen)
    {
        var screens = draft.Screens;
        var node = screen ? draft.Screen(key).EditPage() : EditLayer();
        JsonObject EditLayer() { var (owner, index) = FindLayer(screens, key); return owner.Edit(index); }

        string[] parts = field.Split('.');
        JsonObject parent = node;
        foreach (var part in parts[..^1]) parent = parent[part] as JsonObject ?? throw new InvalidOperationException($"Missing property '{field}'.");
        string member = parts[^1];
        // Only the screen background may be added when absent; all other fields belong to an existing control.
        if (!parent.ContainsKey(member) && !(screen && field == "background")) throw new InvalidOperationException($"Missing property '{field}'.");
        string trimmed = value.Trim();
        JsonNode parsed;
        if (field == "name")
        {
            if (trimmed.Length == 0 || (screen && (node["name"]?.GetValue<string>() == StudioRules.OfflineName ||
                screens.Any(s => s.Key != key && string.Equals(s.Page["name"]?.GetValue<string>(), trimmed, StringComparison.OrdinalIgnoreCase)))))
                throw new InvalidOperationException("Enter a unique, nonempty screen name or a nonempty layer name.");
            parsed = JsonValue.Create(trimmed);
        }
        else if (!screen && field == "controlId")
        {
            if (node[member] is null || !int.TryParse(trimmed, out int id) || id is < 1 or > 65535 ||
                screens.SelectMany(s => s.Layers).Any(l => l["key"]?.GetValue<string>() != key && l[member]?.GetValue<int>() == id))
                throw new InvalidOperationException("Enter an unused Control ID from 1 to 65535.");
            parsed = JsonValue.Create(id);
        }
        else if (screen && field == "background") parsed = Parse(PropertyRule.Color, field, value, node);
        else if (!screen && ControlCatalog.Find(node["kind"]?.GetValue<string>())?.Properties.TryGetValue(field, out var rule) == true)
            parsed = Parse(rule, field, value, node);
        else throw new InvalidOperationException($"Property '{field}' cannot be edited.");
        parent[member] = parsed;
    }

    // The text a person or an agent gave for one property, as the document keeps it
    private static JsonValue Parse(PropertyRule rule, string field, string value, JsonObject control)
    {
        if (rule == PropertyRule.Text) return JsonValue.Create(value);
        string trimmed = value.Trim();
        if (rule == PropertyRule.Color)
        {
            string color = trimmed.StartsWith('#') ? trimmed : "#" + trimmed;
            if (color.Length is not (7 or 9) || !color[1..].All(Uri.IsHexDigit)) throw new InvalidOperationException("Enter a color as #RRGGBB or #AARRGGBB.");
            return JsonValue.Create(color.ToUpperInvariant());
        }
        bool fits = int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && rule switch
        {
            PropertyRule.NotNegative => number >= 0,
            PropertyRule.Positive => number > 0,
            PropertyRule.RangeStart => !(number >= control["max"]?.GetValue<int>()),
            _ => !(number <= control["min"]?.GetValue<int>())
        };
        return fits ? JsonValue.Create(number) : throw new InvalidOperationException($"Invalid value for {field}.");
    }
}

// The look of a layer taken from it, to give to others (05-058)
public sealed record LayerLook(string Kind, JsonObject Fields)
{
    // Whether a layer of this kind can take something of it
    public bool Fits(string? kind, bool hasFont) => kind == Kind || (hasFont && Fields.ContainsKey("font"));
}

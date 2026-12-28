using System.Text.Json.Nodes;

namespace Editor.Core.Model;

public sealed partial class Document
{
    // The words of a control as they are typed on the canvas (05-118). A label has one text, a button one for each state.
    // Normal's goes to all of them while they say the same: the button would show its former words when it is pressed.
    // Where they differ, and for another state, only the one named is changed.
    public Document WithText(string layerKey, string role, string text)
    {
        var draft = new Draft(this);
        var (owner, index) = FindLayer(draft.Screens, layerKey);
        string field = ControlCatalog.TextField(owner.Layers[index]["kind"]?.GetValue<string>(), role)
            ?? throw new InvalidOperationException($"Layer '{layerKey}' has no text.");
        string? Said(string of) => (owner.Layers[index]["states"]?[of]?["text"] as JsonValue)?.GetValue<string>();
        var normal = DocumentRules.Roles[0];
        bool together = field != "text" && role == normal && Said(normal) is { } same && DocumentRules.Roles.All(one => Said(one) == same);
        SetProperty(draft, layerKey, field, text, screen: false);
        // A component's instance has passed Normal's on already
        if (together)
            foreach (string other in DocumentRules.Roles.Where(other => Said(other) != text))
                SetProperty(draft, layerKey, ControlCatalog.TextField("button", other)!, text, screen: false);
        return new Document(draft);
    }
}

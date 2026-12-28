using Editor.Core.Model;

namespace Editor.Core.Editing;

// The words of one control typed in their place on the canvas (05-118), as Figma's text. Which control it is belongs to the
// view, as the state shown does; the document gets the words once, when the typing ends.
public sealed partial class EditorSession
{
    private string? typedKey;

    // The canvas leaves its words out: the field they are typed in stands there. Asked for every layer drawn.
    // Another selection, a layer that is gone, Logic and Try end it by themselves.
    public string? TextEdited => typedKey is { } key && CanEdit && Selected.Count == 1 && Selected[0] == key ? key : null;

    // Whether its words can be typed on the canvas. A locked one keeps its place alone, a hidden one is not seen.
    public bool HasText(string? key) => CanEdit && Layer(key) is { Hidden: false } layer && ControlCatalog.TextField(layer.Kind, StateOf(layer.Key)) is not null;

    // The words it is drawn with, those of the state shown
    public string TextOf(string key) => Layer(key) is { } layer && ControlCatalog.TextField(layer.Kind, StateOf(key)) is { } field
        ? LayerView.At(layer.ReadData, field) ?? "" : throw new InvalidOperationException($"Layer '{key}' has no text.");

    public void BeginText(string key)
    {
        if (!HasText(key)) throw new InvalidOperationException($"Layer '{key}' has no text to edit.");
        if (Selected.Count != 1 || Selected[0] != key) Select(key);  // the same one again would bring Normal back
        typedKey = key;
    }

    // null: the words stay as they were
    public void EndText(string? text)
    {
        var key = TextEdited;
        typedKey = null;
        if (key is null || text is null || text == TextOf(key)) return;
        string role = StateOf(key);
        Commit(history.Apply(document => document.WithText(key, role, text)));
    }
}

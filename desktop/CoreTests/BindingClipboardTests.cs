using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

internal static partial class Program
{
    static void CheckBindingClipboard()
    {
        const string target = "open-audio";
        var fixture = JsonNode.Parse(ComponentInstanceFixture)!;
        fixture["integrations"] = JsonNode.Parse("""
            { "acme": { "version": 1, "bindingFormat": "jilo/bindings-1",
              "bindings": [{ "key": "mute", "target": "open-audio", "data": {} }] } }
            """);
        var doc = Document.Read(fixture.ToJsonString());
        var session = new EditorSession(doc);
        session.Select(target);
        var ordinaryCopy = LayerClip.Read(session.CopySelection().Write())!;
        session.DeleteSelection();
        session.PasteInPlace(ordinaryCopy);
        Check(session.Document.Bindings.Single().Missing && session.Layer(target) is null && session.Selection != target,
            "binding clipboard: a copy followed by delete cannot restore the missing target");

        session = new EditorSession(doc);
        session.Select(target);
        LayerClip? cut = null;
        session.CutSelection(clip => cut = LayerClip.Read(clip.Write()));
        Check(session.Document.Bindings.Single().Missing, "binding clipboard: a successful cut leaves the binding missing until paste");
        session.PasteInPlace(cut!);
        Check(!session.Document.Bindings.Single().Missing && session.Selection == target,
            "binding clipboard: the exact local cut restores the target identity");
        session.PasteInPlace(cut!);
        Check(session.Selection != target && session.Layer(target) is not null && session.Document.Bindings.Count == 1,
            "binding clipboard: repeating a cut paste duplicates the layer without duplicating the binding");

        session = new EditorSession(doc);
        session.Select(target);
        session.CutSelection(clip => cut = LayerClip.Read(clip.Write()));
        Check(session.Undo() && session.Redo(), "binding clipboard: undo and redo the cut");
        session.PasteInPlace(cut!);
        Check(session.Document.Bindings.Single().Missing && session.Selection != target,
            "binding clipboard: undo and redo invalidate the pending cut authorization");

        session = new EditorSession(doc);
        session.Select(target);
        session.CutSelection(clip => cut = LayerClip.Read(clip.Write()));
        var foreign = new EditorSession(session.Document);
        foreign.PasteInPlace(cut!);
        Check(foreign.Document.Bindings.Single().Missing && foreign.Selection != target,
            "binding clipboard: a cut from another session never restores a missing target");
    }
}

using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Core.Agent;

// 05-008, step 4: the editor and an agent run one operation, so the same request gives the same document.
internal static partial class Program
{
    static void CheckOperations()
    {
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        (StudioDocument Document, EditorSession Session) Editor(string source, string target)
        {
            var session = new EditorSession(audio);
            session.SetMode(EditorMode.Logic);
            session.CreateLink(source, target);
            return (session.Document, session);
        }
        (StudioDocument Document, JsonObject Result) Agent(string source, string action, string target) => StudioCommands.Apply(audio, new JsonObject
        {
            ["op"] = "addLink", ["source"] = source, ["event"] = "press", ["action"] = action, ["target"] = target
        });

        var editor = Editor("open-volume", "home");
        var agent = Agent("open-volume", "navigate", "home");
        Check(agent.Document.Serialize() == editor.Document.Serialize() && editor.Document.Behavior!.Links.Count == 4 &&
            agent.Result["key"]!.GetValue<string>() == editor.Document.Behavior.Links[^1].Key && editor.Session.Undo() && !editor.Session.CanUndo,
            "a new link is the same document from the editor and from an agent, one undo step");
        var shown = Editor("open-audio", "volume").Document;
        Check(shown.Serialize() == Agent("open-audio", "showPopup", "volume").Document.Serialize() &&
            shown.Behavior!.Links[^1].Action == StudioAction.ShowPopup, "a link to a popup shows it, from the editor and from an agent");

        var again = Agent("open-audio", "navigate", "audio");
        var repeated = Editor("open-audio", "audio");
        Check(repeated.Document.Behavior!.Links.Count == 3 && !repeated.Session.CanUndo && again.Document.Behavior!.Links.Count == 3 &&
            again.Result["key"]!.GetValue<string>() == "to-audio", "a link that exists is not added twice; an agent gets its key");

        // The inspector offers only fields the layer has; any other caller gets a reason, not a crash
        Reject(() => audio.WithProperty("open-audio", "min", "1"), "a property the layer does not have");
        Reject(() => audio.WithProperty("nowhere", "name", "Hall", screen: true), "a property of an unknown screen");
    }
}

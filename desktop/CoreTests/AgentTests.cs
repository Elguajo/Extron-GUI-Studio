using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Model;
using Editor.Core.Agent;

// 04-004: the commands agents use. Input → expected result as written in docs/history/04-004-agent-api.md.
internal static partial class Program
{
    static void CheckAgent(string dir)
    {
        var names = EditorCommands.Operations.Select(op => op.Name).ToList();
        Check(names.Count == names.Distinct().Count() && EditorCommands.Operations.All(op =>
                op.Parameters["properties"]!.AsObject().All(field => op.Parameters["required"]!.AsArray().Any(name => name!.GetValue<string>() == field.Key)
                    != field.Value!["description"]!.GetValue<string>().StartsWith("Optional: ", StringComparison.Ordinal))),
            "agent catalog: unique names, every field described, and required unless it says it is optional");

        string sample = Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json");
        var audio = Document.Read(File.ReadAllText(sample));
        JsonArray Ops(string json) => JsonNode.Parse(json)!.AsArray();

        // A page and a link to it in one batch: "$0" is the key operation 0 returned
        var (linked, results) = EditorCommands.ApplyAll(audio, Ops("""
            [{"op":"addPage","name":"Settings"},
             {"op":"addLink","source":"open-volume","event":"release","action":"navigate","target":"$0"}]
            """));
        string page = results[0]!["key"]!.GetValue<string>();
        var link = linked.Behavior!.Links.Single(l => l.Key == results[1]!["key"]!.GetValue<string>());
        Check(page == "page-1" && link.Target == page && link.Event == ControlEvent.Release && linked.Behavior.Issues.Count == 0,
            "agent batch: addPage then addLink to \"$0\" links the new page");
        var changes = EditorCommands.Describe(audio, linked).Select(c => c!["change"]!.GetValue<string>()).ToList();
        Check(changes.SequenceEqual(["screenAdded", "linkAdded"]), "agent describes a batch: screen added, link added");

        Reject(() => EditorCommands.ApplyAll(audio, Ops("""[{"op":"moveLayer","layer":"open-audio","dx":10,"dy":0},{"op":"deleteLayer","layer":"nope"}]""")),
            "agent batch with a bad second operation changes nothing");
        Reject(() => EditorCommands.ApplyAll(audio, Ops("""[{"op":"addLink","source":"open-audio","event":"press","action":"navigate","target":"volume"}]""")),
            "agent cannot navigate to a popup");
        Reject(() => EditorCommands.ApplyAll(audio, Ops("""[{"op":"addLink","source":"home","event":"press","action":"navigate","target":"audio"}]""")),
            "agent cannot link from something that is not a button");
        Reject(() => EditorCommands.ApplyAll(audio, Ops("""[{"op":"moveLayer","layer":"open-audio","dx":1,"dy":0,"controlId":1}]""")),
            "agent operation with an unknown field");
        Reject(() => EditorCommands.ApplyAll(audio, Ops("""[{"op":"setStartPage","page":"$3"}]""")), "agent reference to a missing result");
        Reject(() => EditorCommands.ApplyAll(audio, Ops("""[{"op":"moveLayer","layer":"open-audio","dx":"10","dy":0}]""")),
            "agent number given as text");

        var copy = EditorCommands.ApplyAll(audio, Ops("""[{"op":"duplicateLayer","layer":"open-audio"}]"""));
        var added = EditorCommands.Describe(audio, copy.Document)[0]!;
        Check(added["change"]!.GetValue<string>() == "layerAdded" && added.Id("controlId") is not 8101,
            "agent copy gets a new Control ID from the core");
        var overview = EditorCommands.Overview(audio);
        Check(overview["screens"]!.AsArray().Count == 3 && overview["links"]!.AsArray().Count == 3 &&
            overview["issues"]!.AsArray() is [{ } dead] && (string)dead["screen"]! == "audio" && (string)dead["severity"]! == "warning" && overview["size"]!["width"]!.GetValue<int>() == audio.Size.Width,
            "agent overview: three screens, three links, a warning of the page with no way on");
        var outside = EditorCommands.ApplyAll(audio, Ops("""[{"op":"placeLayer","layer":"open-audio","x":-5,"y":0}]""")).Document;
        Check(EditorCommands.Check(outside).Any(i => i!["layer"]?.GetValue<string>() == "open-audio"),
            "agent check warns about a layer outside the panel");

        // The file-backed workspace: revision check, dry run, one undo step, an editor saving in between
        string root = Path.Combine(dir, "agent");
        Directory.CreateDirectory(root);
        File.Copy(sample, Path.Combine(root, "audio.studio.json"));
        using var workspace = new AgentWorkspace(root);
        Reject(() => workspace.Overview("../outside.studio.json"), "agent cannot leave the project folder");
        var read = workspace.Overview("audio.studio.json");
        string revision = read["revision"]!.GetValue<string>();
        string before = File.ReadAllText(Path.Combine(root, "audio.studio.json"));
        var move = Ops("""[{"op":"placeLayer","layer":"open-audio","x":400,"y":300},{"op":"moveLayer","layer":"open-volume","dx":0,"dy":20}]""");

        var dry = workspace.Edit("audio.studio.json", revision, move.DeepClone().AsArray(), dryRun: true);
        Check(dry["changes"]!.AsArray().Count == 2 && File.ReadAllText(Path.Combine(root, "audio.studio.json")) == before,
            "agent dry run lists two moves and leaves the file as it was");
        Reject(() => workspace.Edit("audio.studio.json", "0BAD", move.DeepClone().AsArray(), dryRun: false),
            "agent edit from an old revision is a conflict");
        var done = workspace.Edit("audio.studio.json", revision, move.DeepClone().AsArray(), dryRun: false);
        var saved = Document.Read(File.ReadAllText(Path.Combine(root, "audio.studio.json")));
        Check(done["revision"]!.GetValue<string>() != revision && done["canUndo"]!.GetValue<bool>() &&
            EditorCommands.Layer(saved, "open-audio")["layer"]!["rect"]!.ToJsonString() == "[400,300,172,66]",
            "agent edit is saved at once with a new revision");
        workspace.Undo("audio.studio.json");
        Check(JsonNode.DeepEquals(Document.Read(File.ReadAllText(Path.Combine(root, "audio.studio.json"))).Snapshot(), audio.Snapshot()),
            "agent batch undoes in one step: coordinates and IDs as before");

        // The editor saves the project in between: the agent's next read sees it, an edit from the old revision does not apply
        string current = workspace.Overview("audio.studio.json")["revision"]!.GetValue<string>();
        using (var editor = ProjectFile.Open(Path.Combine(root, "audio.studio.json")))
            editor.Save(editor.Saved.MoveLayer("close-volume", 5, 5));
        var again = workspace.Overview("audio.studio.json");
        Check(again["reloaded"]?.GetValue<bool>() == true && again["revision"]!.GetValue<string>() != current &&
            EditorCommands.Layer(Document.Read(File.ReadAllText(Path.Combine(root, "audio.studio.json"))), "close-volume")["layer"]!["rect"]!.ToJsonString() == "[29,29,172,66]",
            "agent reads the editor's version and its new revision");
        Reject(() => workspace.Edit("audio.studio.json", current, move.DeepClone().AsArray(), dryRun: false),
            "agent edit from the revision before the editor saved is a conflict");
        Reject(() => workspace.Undo("audio.studio.json"), "agent undo history starts again after an outside save");

        var created = workspace.Create("rooms/board.jilo", "landscape", "Board room");
        workspace.Edit("rooms/board.jilo", created["revision"]!.GetValue<string>(),
            Ops("""[{"op":"addPage","name":"Audio"},{"op":"setStartPage","page":"$0"},{"op":"setOfflinePage","enabled":true}]"""), dryRun: false);
        var board = Document.Read(File.ReadAllText(Path.Combine(root, "rooms", "board.jilo")));
        Check(board.Behavior!.StartPage == "page-2" && board.Snapshot()["offline"]!["enabled"]!.GetValue<bool>(),
            "agent creates a project, adds a page and makes it the start page");
        Reject(() => workspace.Create("rooms/board.jilo", "landscape", "Again"), "agent does not overwrite a project");
        workspace.Create("rooms/own.jilo", "landscape", "Own");
        Check(workspace.Overview("rooms/own.jilo")["revision"] is not null && Document.Read(File.ReadAllText(Path.Combine(root, "rooms", "own.jilo"))).Name == "Own",
            "agent creates and reads .jilo");
        Reject(() => workspace.Create("rooms/own.gdl", "landscape", "Own"), "agent does not write a project into a GDL file");
    }
}

using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;
using Editor.Core.Agent;

// 05-008, step 4: the editor and an agent run one operation, so the same request gives the same document.
internal static partial class Program
{
    static void CheckOperations()
    {
        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        (Document Document, EditorSession Session) Editor(string source, string target)
        {
            var session = new EditorSession(audio);
            session.SetMode(EditorMode.Logic);
            session.CreateLink(source, target);
            return (session.Document, session);
        }
        (Document Document, JsonObject Result) Agent(string source, string action, string target) => EditorCommands.Apply(audio, new JsonObject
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
            shown.Behavior!.Links[^1].Action == LinkAction.ShowPopup, "a link to a popup shows it, from the editor and from an agent");

        var again = Agent("open-audio", "navigate", "audio");
        var repeated = Editor("open-audio", "audio");
        Check(repeated.Document.Behavior!.Links.Count == 3 && !repeated.Session.CanUndo && again.Document.Behavior!.Links.Count == 3 &&
            again.Result["key"]!.GetValue<string>() == "to-audio", "a link that exists is not added twice; an agent gets its key");

        var release = audio.AddLink("open-audio", ControlEvent.Release, LinkAction.Navigate, "audio");
        var distinct = release.Document;
        var collision = new EditorSession(distinct);
        collision.SetMode(EditorMode.Logic);
        collision.EditLink(release.Key, ControlEvent.Press);
        var (agentCollision, _) = EditorCommands.ApplyAll(distinct, JsonNode.Parse($$"""[{"op":"editLink","link":"{{release.Key}}","event":"press","action":"navigate"}]""")!.AsArray());
        Check(collision.Document.Serialize() == distinct.Serialize() && !collision.CanUndo && agentCollision.Serialize() == distinct.Serialize(),
            "editing a link into an existing action leaves both distinct links and history intact, for the editor and agent");

        // The inspector offers only fields the layer has; any other caller gets a reason, not a crash
        Reject(() => audio.WithProperty("open-audio", "min", "1"), "a property the layer does not have");
        Reject(() => audio.WithProperty("nowhere", "name", "Hall", screen: true), "a property of an unknown screen");

        // One edit in the editor and one batch from an agent: the same document and one undo step; every bad batch is
        // refused and leaves the document alone.
        void Same(string what, EditorMode mode, Action<EditorSession> edit, string batch, params string[] bad)
        {
            string before = audio.Serialize();
            var session = new EditorSession(audio);
            session.SetMode(mode);
            edit(session);
            string after = session.Document.Serialize();
            var (document, _) = EditorCommands.ApplyAll(audio, JsonNode.Parse(batch)!.AsArray());
            Check(after != before && document.Serialize() == after && session.Undo() && !session.CanUndo && session.Document.Serialize() == before &&
                session.Redo() && session.Document.Serialize() == after, $"{what}: the editor and an agent get the same document, one undo step");
            foreach (string op in bad) Reject(() => EditorCommands.ApplyAll(audio, JsonNode.Parse(op)!.AsArray()), $"{what}, refused");
            if (audio.Serialize() != before) throw new Exception($"{what}: a refused operation changed the document");
        }

        foreach (string kind in new[] { "button", "label", "shape", "slider" })
            Same($"new {kind}", EditorMode.Design, s => { s.ShowScreen("audio"); s.AddLayer(kind, new PixelRect(700, 500, 160, 60)); },
                $$"""[{"op":"addControl","screen":"audio","kind":"{{kind}}","x":700,"y":500,"width":160,"height":60}]""");
        Same("new popup", EditorMode.Design, s => s.AddScreen(popup: true), """[{"op":"addPopup","name":"Popup 1"}]""",
            """[{"op":"addPopup","name":"Volume"}]""", """[{"op":"addPopup","name":" "}]""",
            """[{"op":"addControl","screen":"audio","kind":"gauge","x":0,"y":0,"width":10,"height":10}]""",
            """[{"op":"addControl","screen":"audio","kind":"button","x":0,"y":0,"width":0,"height":10}]""",
            """[{"op":"addControl","screen":"hall","kind":"button","x":0,"y":0,"width":10,"height":10}]""");
        Same("screen deleted", EditorMode.Design, s => s.DeleteScreen("audio"), """[{"op":"deleteScreen","screen":"audio"}]""");
        Same("screen copied", EditorMode.Design, s => s.DuplicateScreen("volume"), """[{"op":"duplicateScreen","screen":"volume"}]""");
        Same("screen order", EditorMode.Design, s => s.ReorderScreen("audio", 0), """[{"op":"reorderScreen","screen":"audio","index":0}]""");
        Same("size", EditorMode.Design, s => s.SetRect("open-audio", new PixelRect(10, 20, 300, 90)),
            """[{"op":"setRect","layer":"open-audio","x":10,"y":20,"width":300,"height":90}]""",
            """[{"op":"setRect","layer":"open-audio","x":10,"y":20,"width":0,"height":90}]""",
            """[{"op":"setRect","layer":"home","x":10,"y":20,"width":10,"height":90}]""");
        Same("layer name", EditorMode.Design, s => s.EditProperty("open-audio", "name", " Sound "),
            """[{"op":"setProperty","layer":"open-audio","field":"name","value":" Sound "}]""",
            """[{"op":"setProperty","layer":"open-audio","field":"name","value":" "}]""");
        Same("state colour", EditorMode.Design, s => s.EditProperty("open-audio", "states.normal.fill", "00aa55"),
            """[{"op":"setProperty","layer":"open-audio","field":"states.normal.fill","value":"00aa55"}]""",
            """[{"op":"setProperty","layer":"open-audio","field":"states.normal.fill","value":"green"}]""",
            """[{"op":"setProperty","layer":"open-audio","field":"states.hover.fill","value":"#00AA55"}]""",
            """[{"op":"setProperty","layer":"open-audio","field":"max","value":"5"}]""",
            """[{"op":"setProperty","layer":"open-audio","field":"kind","value":"label"}]""",
            """[{"op":"setProperty","layer":"open-audio","field":"controlId","value":"900"}]""");
        Same("state text", EditorMode.Design, s => s.EditProperty("open-audio", "states.normal.text", "$5"),
            """[{"op":"setProperty","layer":"open-audio","field":"states.normal.text","value":"$5"}]""");
        Same("page name", EditorMode.Design, s => s.EditProperty("audio", "name", "Mix", screen: true),
            """[{"op":"setScreenProperty","screen":"audio","field":"name","value":"Mix"}]""",
            """[{"op":"setScreenProperty","screen":"audio","field":"name","value":"home"}]""",
            """[{"op":"setScreenProperty","screen":"offline","field":"name","value":"Away"}]""");
        Same("page background", EditorMode.Design, s => s.EditProperty("audio", "background", "#335577", screen: true),
            """[{"op":"setScreenProperty","screen":"audio","field":"background","value":"#335577"}]""");

        string linkKey = audio.Behavior!.Links.Single(l => l.Action == LinkAction.ShowPopup).Key;
        Same("link event", EditorMode.Logic, s => s.EditLink("to-audio", ControlEvent.Release),
            """[{"op":"editLink","link":"to-audio","event":"release","action":"navigate"}]""",
            """[{"op":"editLink","link":"to-audio","event":"hold","action":"navigate"}]""",
            """[{"op":"editLink","link":"to-audio","event":"press","action":"showPopup"}]""",
            """[{"op":"editLink","link":"to-nowhere","event":"press","action":"navigate"}]""");
        Same("link action", EditorMode.Logic, s => s.EditLink(linkKey, ControlEvent.Press, LinkAction.HidePopup),
            $$"""[{"op":"editLink","link":"{{linkKey}}","event":"press","action":"hidePopup"}]""");
        // 05-017: the arrow's end on another screen. The action follows the target; key, button and event stay
        Same("link target", EditorMode.Logic, s => s.RetargetLink("to-audio", "home"),
            """[{"op":"retargetLink","link":"to-audio","target":"home"}]""",
            """[{"op":"retargetLink","link":"to-audio","target":"hall"}]""",
            """[{"op":"retargetLink","link":"to-audio","target":"offline"}]""",
            """[{"op":"retargetLink","link":"to-audio","target":"open-volume"}]""",
            """[{"op":"retargetLink","link":"to-nowhere","target":"home"}]""");
        Same("link to a popup", EditorMode.Logic, s => s.RetargetLink("to-audio", "volume"), """[{"op":"retargetLink","link":"to-audio","target":"volume"}]""");
        var shows = audio.RetargetLink("to-audio", "volume").Behavior!;
        var hides = audio.Behavior!.Links.Single(l => l.Action == LinkAction.HidePopup);
        Check(shows.Links.Single(l => l.Key == "to-audio") is { Action: LinkAction.ShowPopup, Target: "volume", Event: ControlEvent.Press, Source: "open-audio" } &&
            shows.Links.Select(l => l.Key).SequenceEqual(audio.Behavior!.Links.Select(l => l.Key)) && shows.Issues.Count == 0, "a link led to a popup shows it and keeps its key, place, button and event");
        var second = new EditorSession(audio);
        second.AddScreen(popup: true);
        string other = second.ActiveScreen;
        Check(second.Document.RetargetLink(hides.Key, other).Behavior!.Links.Single(l => l.Key == hides.Key) is { Action: LinkAction.HidePopup } moved && moved.Target == other,
            "a link that hides a popup hides the other one");
        var twin = audio.AddLink("open-audio", ControlEvent.Press, LinkAction.Navigate, "home");
        var twins = new EditorSession(twin.Document);
        twins.SetMode(EditorMode.Logic);
        twins.RetargetLink(twin.Key, "audio");
        twins.RetargetLink("to-audio", "audio");
        Check(!twins.CanUndo && ReferenceEquals(twins.Document, twin.Document), "a link led where its button leads already, or where it was, changes nothing");
        twins.SetMode(EditorMode.Design);
        twins.RetargetLink("to-audio", "volume");
        Check(!twins.CanUndo, "Design does not lead links");
        Check(EditorCommands.Describe(audio, audio.RetargetLink("to-audio", "volume")).Select(c => c!["change"]!.GetValue<string>()).SequenceEqual(["linkChanged"]), "an agent is told the link changed");
        Same("link removed", EditorMode.Logic, s => s.EditLink("to-audio", null), """[{"op":"removeLink","link":"to-audio"}]""",
            """[{"op":"removeLink","link":"to-nowhere"}]""");
        // A link whose popup is gone keeps its place and may still change its event, in the editor too
        var orphaned = audio.Snapshot();
        orphaned["popups"]!.AsArray().Clear();
        var broken = Document.Read(new JsonObject { ["schema"] = "jilo/4", ["document"] = orphaned }.ToJsonString());
        var repair = new EditorSession(broken);
        repair.SetMode(EditorMode.Logic);
        repair.EditLink(linkKey, ControlEvent.Release);
        Check(repair.Document.Behavior!.Links.Single(l => l.Key == linkKey).Event == ControlEvent.Release && repair.Document.Behavior.Issues.Count == broken.Behavior!.Issues.Count,
            "a link that lost its target still changes its event");
        repair.RetargetLink(linkKey, "audio");
        Check(!repair.Document.Behavior!.Issues.Any(issue => issue.LinkKey == linkKey) && repair.Undo(), "a link that lost its target is repaired by a new one");
        repair.EditLink("to-nowhere", null);
        Check(repair.Undo() && !repair.CanUndo, "the editor ignores a link that is gone");

        var (two, made) = EditorCommands.ApplyAll(audio, JsonNode.Parse("""
            [{"op":"duplicateLayers","layers":["open-audio"]},{"op":"addControl","screen":"home","kind":"label","x":5,"y":6,"width":70,"height":20},
             {"op":"moveLayers","layers":["$0","$1"],"dx":1,"dy":2}]
            """)!.AsArray());
        string copied = made[0]!["keys"]![0]!.GetValue<string>(), label = made[1]!["key"]!.GetValue<string>();
        Check(EditorCommands.Layer(two, copied)["layer"]!["rect"]![0]!.GetValue<int>() == new EditorSession(audio).RectOf("open-audio").X + 13 &&
            EditorCommands.Layer(two, label)["layer"]!["rect"]!.ToJsonString() == "[6,8,70,20]", "agent batch: \"$N\" in a list of layers is every key of that result");
        Reject(() => EditorCommands.ApplyAll(audio, JsonNode.Parse("""[{"op":"moveLayers","layers":["$4"],"dx":1,"dy":2}]""")!.AsArray()), "agent list with a missing result");

        // Groups: two layers of Home, the rest of the document stays
        audio = two;
        string pair = $"[\"open-audio\",\"{label}\"]";
        EditorSession Group(EditorSession s) { s.SelectMany(["open-audio", label]); return s; }
        string[] strangers = ["""["open-audio","close-volume"]""", """["open-audio","nobody"]""", "[]", "\"open-audio\""];
        Same("group move", EditorMode.Design, s => Group(s).Nudge(10, -3), $$"""[{"op":"moveLayers","layers":{{pair}},"dx":10,"dy":-3}]""",
            [.. strangers.Select(keys => $$"""[{"op":"moveLayers","layers":{{keys}},"dx":10,"dy":-3}]"""),
                $$"""[{"op":"moveLayers","layers":{{pair}},"dx":2147483647,"dy":0}]"""]);
        Same("group copy", EditorMode.Design, s => Group(s).DuplicateSelection(), $$"""[{"op":"duplicateLayers","layers":{{pair}}}]""",
            [.. strangers.Select(keys => $$"""[{"op":"duplicateLayers","layers":{{keys}}}]""")]);
        Same("group delete", EditorMode.Design, s => Group(s).DeleteSelection(), $$"""[{"op":"deleteLayers","layers":{{pair}}}]""",
            [.. strangers.Select(keys => $$"""[{"op":"deleteLayers","layers":{{keys}}}]""")]);
        Same("group forward", EditorMode.Design, s => { s.Select("open-audio"); s.ReorderSelection(up: true); },
            """[{"op":"stepLayers","layers":["open-audio"],"forward":true}]""",
            [.. strangers.Select(keys => $$"""[{"op":"stepLayers","layers":{{keys}},"forward":true}]""")]);
        Same("group backward", EditorMode.Design, s => { s.SelectMany([copied, label]); s.ReorderSelection(up: false); },
            $$"""[{"op":"stepLayers","layers":["{{copied}}","{{label}}"],"forward":false}]""");
        Same("group to the front", EditorMode.Design, s => { s.SelectMany([label, "open-audio"]); s.StackSelection(front: false); s.StackSelection(front: true); s.Undo(); s.Undo(); s.Redo(); },
            $$"""[{"op":"stackLayers","layers":{{pair}},"front":false}]""",
            [.. strangers.Select(keys => $$"""[{"op":"stackLayers","layers":{{keys}},"front":false}]""")]);
        Same("group to another page", EditorMode.Design, s => s.TransferLayers(new Dictionary<string, PixelRect>
            {
                ["open-audio"] = new(300, 310, 172, 66), [label] = new(1, 2, 70, 20)
            }, "audio"),
            $$"""
            [{"op":"moveLayersToScreen","layers":{{pair}},"screen":"audio"},{"op":"setRect","layer":"open-audio","x":300,"y":310,"width":172,"height":66},
             {"op":"setRect","layer":"{{label}}","x":1,"y":2,"width":70,"height":20}]
            """, $$"""[{"op":"moveLayersToScreen","layers":{{pair}},"screen":"hall"}]""");
        Same("group align", EditorMode.Design, s => Group(s).AlignSelection(LayerAlign.Bottom),
            $$"""[{"op":"alignLayers","layers":{{pair}},"align":"bottom"}]""",
            [.. strangers.Select(keys => $$"""[{"op":"alignLayers","layers":{{keys}},"align":"bottom"}]"""),
                $$"""[{"op":"alignLayers","layers":{{pair}},"align":"middle"}]""", $$"""[{"op":"alignLayers","layers":{{pair}},"align":3}]"""]);
        string trio = $"[\"open-audio\",\"{copied}\",\"{label}\"]";
        EditorSession Trio(EditorSession s) { s.SelectMany(["open-audio", copied, label]); return s; }
        Same("group equal gaps", EditorMode.Design, s => Trio(s).SpaceSelection(LayerAxis.Horizontal),
            $$"""[{"op":"distributeLayers","layers":{{trio}},"axis":"horizontal"}]""",
            [.. strangers.Select(keys => $$"""[{"op":"distributeLayers","layers":{{keys}},"axis":"horizontal"}]"""),
                $$"""[{"op":"distributeLayers","layers":{{pair}},"axis":"horizontal"}]""", $$"""[{"op":"distributeLayers","layers":{{trio}},"axis":"diagonal"}]"""]);
        Same("group gap in pixels", EditorMode.Design, s => Trio(s).SpaceSelection(LayerAxis.Vertical, 16),
            $$"""[{"op":"spaceLayers","layers":{{trio}},"axis":"vertical","gap":16}]""",
            [.. strangers.Select(keys => $$"""[{"op":"spaceLayers","layers":{{keys}},"axis":"vertical","gap":16}]"""),
                $$"""[{"op":"spaceLayers","layers":{{trio}},"axis":"vertical","gap":-1}]""", $$"""[{"op":"spaceLayers","layers":{{trio}},"axis":"vertical","gap":801}]""",
                $$"""[{"op":"spaceLayers","layers":{{trio}},"axis":"vertical","gap":"1.5"}]""", $$"""[{"op":"spaceLayers","layers":{{trio}},"axis":"vertical"}]"""]);
        Same("group gaps larger", EditorMode.Design, s => Trio(s).StepSelectionGaps(LayerAxis.Horizontal, 7),
            $$"""[{"op":"stepGaps","layers":{{trio}},"axis":"horizontal","by":7}]""",
            [.. strangers.Select(keys => $$"""[{"op":"stepGaps","layers":{{keys}},"axis":"horizontal","by":7}]"""),
                $$"""[{"op":"stepGaps","layers":{{trio}},"axis":"diagonal","by":7}]""", $$"""[{"op":"stepGaps","layers":{{trio}},"axis":"horizontal","by":1281}]""",
                $$"""[{"op":"stepGaps","layers":{{trio}},"axis":"horizontal"}]""", """[{"op":"stepGaps","layers":["open-audio"],"axis":"horizontal","by":7}]"""]);
        // 05-136: the same with a key object
        EditorSession Keyed(EditorSession s) { Trio(s).ToggleKeyObject(label); return s; }
        string[] WithKey(string rest) => [$$"""[{{{rest}},"layers":{{trio}},"keyObject":"close-volume"}]""", $$"""[{{{rest}},"layers":{{trio}},"keyObject":3}]"""];
        Same("align by a key object", EditorMode.Design, s => Keyed(s).AlignSelection(LayerAlign.Right),
            $$"""[{"op":"alignLayers","layers":{{trio}},"align":"right","keyObject":"{{label}}"}]""", WithKey("\"op\":\"alignLayers\",\"align\":\"right\""));
        Same("equal gaps round a key object", EditorMode.Design, s => Keyed(s).SpaceSelection(LayerAxis.Horizontal),
            $$"""[{"op":"distributeLayers","layers":{{trio}},"axis":"horizontal","keyObject":"{{label}}"}]""", WithKey("\"op\":\"distributeLayers\",\"axis\":\"horizontal\""));
        Same("a gap round a key object", EditorMode.Design, s => Keyed(s).SpaceSelection(LayerAxis.Vertical, 16),
            $$"""[{"op":"spaceLayers","layers":{{trio}},"axis":"vertical","gap":16,"keyObject":"{{label}}"}]""", WithKey("\"op\":\"spaceLayers\",\"axis\":\"vertical\",\"gap\":16"));
        Same("larger gaps round a key object", EditorMode.Design, s => Keyed(s).StepSelectionGaps(LayerAxis.Horizontal, 7),
            $$"""[{"op":"stepGaps","layers":{{trio}},"axis":"horizontal","by":7,"keyObject":"{{label}}"}]""", WithKey("\"op\":\"stepGaps\",\"axis\":\"horizontal\",\"by\":7"));
        // 05-037: what the Control Panel does to several layers
        Same("group align to the screen", EditorMode.Design, s => Group(s).AlignSelection(LayerAlign.Right, toScreen: true),
            $$"""[{"op":"alignLayersToScreen","layers":{{pair}},"align":"right"}]""",
            [.. strangers.Select(keys => $$"""[{"op":"alignLayersToScreen","layers":{{keys}},"align":"right"}]"""), $$"""[{"op":"alignLayersToScreen","layers":{{pair}},"align":"middle"}]"""]);
        Same("group same width", EditorMode.Design, s => { s.SelectMany([label, "open-audio"]); s.MatchSelection(LayerAxis.Horizontal); },
            $$"""[{"op":"matchLayers","layers":{{pair}},"like":"{{label}}","axis":"horizontal"}]""",
            [.. strangers.Select(keys => $$"""[{"op":"matchLayers","layers":{{keys}},"like":"open-audio","axis":"horizontal"}]"""),
                $$"""[{"op":"matchLayers","layers":{{pair}},"like":"{{copied}}","axis":"horizontal"}]""", """[{"op":"matchLayers","layers":["open-audio"],"like":"open-audio","axis":"horizontal"}]"""]);
        Same("group same size", EditorMode.Design, s => { s.SelectMany([label, "open-audio"]); s.MatchSelection(null); },
            $$"""[{"op":"matchLayers","layers":{{pair}},"like":"{{label}}","axis":"both"}]""", [$$"""[{"op":"matchLayers","layers":{{pair}},"like":"{{label}}","axis":"size"}]"""]);
        // 05-061: a corner of the common frame
        Same("group stretched", EditorMode.Design, s => Group(s).ScaleSelection(new(100, 120, 900, 333)),
            $$"""[{"op":"scaleLayers","layers":{{pair}},"x":100,"y":120,"width":900,"height":333}]""",
            [.. strangers.Select(keys => $$"""[{"op":"scaleLayers","layers":{{keys}},"x":100,"y":120,"width":900,"height":333}]"""),
                $$"""[{"op":"scaleLayers","layers":{{pair}},"x":100,"y":120,"width":0,"height":333}]""", $$"""[{"op":"scaleLayers","layers":{{pair}},"x":100,"y":120,"width":900}]""",
                """[{"op":"scaleLayers","layers":["open-audio"],"x":100,"y":120,"width":900,"height":333}]"""]);
        foreach (var shape in Enum.GetValues<TidyShape>())
            Same($"group tidy {shape}", EditorMode.Design, s => Trio(s).TidySelection(shape),
                $$"""[{"op":"tidyLayers","layers":{{trio}},"shape":"{{shape.ToString().ToLowerInvariant()}}"}]""",
                [.. strangers.Select(keys => $$"""[{"op":"tidyLayers","layers":{{keys}},"shape":"row"}]"""), $$"""[{"op":"tidyLayers","layers":{{trio}},"shape":"pile"}]""",
                    """[{"op":"tidyLayers","layers":["open-audio"],"shape":"row"}]"""]);
        // 05-126: a quarter turn and the mirror images
        foreach (var turn in Enum.GetValues<LayerTurn>())
            Same($"group turn {turn}", EditorMode.Design, s => Group(s).TurnSelection(turn),
                $$"""[{"op":"turnLayers","layers":{{pair}},"turn":"{{char.ToLowerInvariant(turn.ToString()[0]) + turn.ToString()[1..]}}"}]""",
                [.. strangers.Select(keys => $$"""[{"op":"turnLayers","layers":{{keys}},"turn":"right"}]"""), $$"""[{"op":"turnLayers","layers":{{pair}},"turn":"left"}]"""]);
        // Its layers look alike, so one of them is painted first
        var painted = audio.WithProperty("open-audio", "states.normal.fill", "#112233");
        var dressing = new EditorSession(painted);
        dressing.Select("open-audio");
        var look = dressing.SelectionLook!;
        dressing.SelectMany([copied, label]);
        dressing.GiveLook(look);
        var (dressed, _) = EditorCommands.ApplyAll(painted, JsonNode.Parse($$"""[{"op":"copyLook","layers":["{{copied}}","{{label}}"],"from":"open-audio"}]""")!.AsArray());
        Check(dressed.Serialize() == dressing.Document.Serialize() && dressed.Serialize() != painted.Serialize() && dressing.Undo() && !dressing.CanUndo, "group look: the editor and an agent get the same document, one undo step");
        foreach (string op in strangers.Select(keys => $$"""[{"op":"copyLook","layers":{{keys}},"from":"open-audio"}]""").Append($$"""[{"op":"copyLook","layers":{{pair}},"from":"nobody"}]"""))
            Reject(() => EditorCommands.ApplyAll(audio, JsonNode.Parse(op)!.AsArray()), "group look, refused");
        Same("group one value", EditorMode.Design, s => Group(s).EditSelection("name", "Sound"),
            $$"""[{"op":"setProperties","layers":{{pair}},"field":"name","value":"Sound"}]""",
            [.. strangers.Select(keys => $$"""[{"op":"setProperties","layers":{{keys}},"field":"name","value":"Sound"}]"""),
                $$"""[{"op":"setProperties","layers":{{pair}},"field":"name","value":" "}]""", $$"""[{"op":"setProperties","layers":{{pair}},"field":"states.normal.text","value":"A"}]""",
                $$"""[{"op":"setProperties","layers":{{pair}},"field":"controlId","value":"900"}]"""]);
        Same("one layer to the screen", EditorMode.Design, s => { s.Select("open-audio"); s.AlignSelection(LayerAlign.HorizontalCenter); },
            """[{"op":"alignLayers","layers":["open-audio"],"align":"horizontalCenter"}]""");
    }
}

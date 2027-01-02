using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

internal static partial class Program
{
    sealed class ManualClock : TimeProvider
    {
        public long Milliseconds;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Milliseconds;
    }

    // 03-001: undo and redo like PopkaStudio's state.js: whole-document snapshots, one step per drag
    // (beginGesture) and per series of edits with the same key within 1.5 s; Try stays outside the history.
    static void CheckHistory(Document home)
    {
        CheckPageMoves(home);
        var mutePress = new VisualLink("mute-home", "mute", ControlEvent.Press, LinkAction.Navigate, "home");
        var linked = home.WithLinks([mutePress]);
        string original = linked.Serialize();
        var clock = new ManualClock();
        var history = new EditHistory(linked, clock);
        Check(!history.CanUndo && !history.CanRedo && history.Current == linked, "new history has nothing to undo");

        // Delete Volume, undo: it comes back in its place with 104/8102.
        var deleted = history.Apply(d => d.DeleteLayer("volume"));
        Check(PageKeys(deleted).SequenceEqual(["card", "title", "mute"]) && linked.Serialize() == original,
            "delete Volume removes only Volume");
        Check(history.Undo() && history.Current.Serialize() == original && !history.CanUndo && history.CanRedo,
            "undo brings Volume back with 104/8102 in its place");
        var volume = Layer(history.Current, "volume");
        Check(PageKeys(history.Current).SequenceEqual(["card", "title", "mute", "volume"]) &&
            volume.Id("objectId") == 104 && volume.Id("controlId") == 8102,
            "Volume is fourth again as 104/8102");
        Check(history.Redo() && history.Current.Serialize() == deleted.Serialize() && history.Undo(),
            "redo deletes Volume again, undo restores it");

        // Delete Mute: its arrow goes with it (PopkaStudio keeps the tap on the layer); undo restores both by key.
        var noMute = history.Apply(d => d.DeleteLayer("mute"));
        Check(noMute.Behavior!.Links.Count == 0 && noMute.Behavior.Issues.Count == 0, "Mute's arrow is deleted with it");
        history.Undo();
        var session = history.Current.Behavior!.StartPreview();
        Check(history.Current.Serialize() == original && history.Current.Behavior!.Links.Single() == mutePress &&
            session.Dispatch("mute", ControlEvent.Press), "undo restores Mute and its arrow by key");

        // A link that lost its end keeps the key: a new page or copy does not take it over.
        var lostPage = home.WithLinks([mutePress with { Target = "page-1" }]);
        var page = lostPage.AddPage("Audio");
        Check(page.Key == "page-2" && page.Document.Behavior!.Issues.Single() == new LinkIssue("mute-home", "target", "page-1"),
            "new page does not take a missing target's key");
        var lostCopy = home.WithLinks([mutePress with { Source = "mute-2" }]);
        var copy = lostCopy.DuplicateLayer("mute");
        Check(copy.Key == "mute-3" && copy.Document.Behavior!.Issues.Single() == new LinkIssue("mute-home", "source", "mute-2"),
            "copy does not take a missing source's key");

        // A drag is one step; redo restores the coordinates and the IDs.
        history.BeginGesture();
        for (int i = 0; i < 3; i++) history.Apply(d => d.MoveLayer("mute", 5, 2));
        history.EndGesture();
        var dragged = history.Current;
        Check(Rect(dragged, "mute").SequenceEqual([127, 224, 172, 66]), "drag moves Mute by 15,6");
        Check(history.Undo() && history.Current.Serialize() == original && !history.CanUndo, "one undo for the whole drag");
        Check(history.Redo() && history.Current.Serialize() == dragged.Serialize() &&
            Layer(history.Current, "mute").Id("objectId") == 103 &&
            Layer(history.Current, "mute").Id("controlId") == 8101, "redo restores the drag with 103/8101");
        history.BeginGesture();
        history.Apply(d => d.MoveLayer("mute", 4, 0));
        history.Apply(d => d.MoveLayer("mute", -4, 0));
        history.EndGesture();
        Check(history.Current.Serialize() == dragged.Serialize() && history.Undo() && history.Current.Serialize() == original,
            "a drag back to the start leaves no step");
        history.Redo();

        // Typing into one field is one step while edits come within 1.5 s of each other.
        string Typed(string text) => history.Apply(d => Edit(d, data => Layer(data, "mute")["states"]!["feedback"]!["text"] = text),
            "mute.feedback.text").Serialize();
        clock.Milliseconds = 10_000;
        Typed("A");
        clock.Milliseconds += 500;
        Typed("Au");
        clock.Milliseconds += 1400;
        string aud = Typed("Aud");
        clock.Milliseconds += 1600;
        string audio = Typed("Audio");
        Check(history.Undo() && history.Current.Serialize() == aud, "a pause of 1.6 s starts a new step");
        Check(history.Undo() && history.Current.Serialize() == dragged.Serialize(), "A, Au, Aud are one step");
        Check(history.Redo() && history.Redo() && history.Current.Serialize() == audio && !history.CanRedo &&
            JsonNode.DeepEquals(Layer(history.Current, "mute")["states"]!["normal"], Layer(dragged, "mute")["states"]!["normal"]) &&
            Layer(history.Current, "mute").Id("controlId") == 8101, "redo restores the states with 8101");
        history.Undo();
        Typed("Muted!");
        Check(!history.CanRedo, "a new edit clears redo");
        clock.Milliseconds += 100;
        history.Apply(d => d.MoveLayer("mute", 1, 0), "mute.rect");
        Check(history.Undo() && Text(history.Current) == "Muted!", "another key starts a new step");
        history.Undo();
        history.Undo();
        clock.Milliseconds += 100;
        Typed("Audio");
        Check(history.Undo() && history.Current.Serialize() == dragged.Serialize(), "undo ends a series of edits");

        // Rejected and empty edits leave the history as it was.
        var before = history.Current;
        bool couldUndo = history.CanUndo;
        Reject(() => history.Apply(d => d.DeleteLayer("missing")), "delete of unknown layer");
        Reject(() => history.Apply(d => d.DeleteLayer("home")), "page is not a layer");
        Check(history.Current == before && history.CanUndo == couldUndo && history.CanRedo, "rejected edit adds no step");
        history.Apply(d => d.MoveLayer("mute", 0, 0));
        Check(history.Current == before && history.CanRedo, "edit without change adds no step");

        // Arrows: create, retarget and delete are one step each.
        var audioDoc = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        var arrows = new EditHistory(audioDoc, clock);
        var back = new VisualLink("back-home", "open-volume", ControlEvent.Release, LinkAction.Navigate, "home");
        var created = arrows.Apply(d => d.WithLinks([.. d.Behavior!.Links, back]));
        var retargeted = arrows.Apply(d => d.WithLinks(d.Behavior!.Links.Select(l => l.Key == "back-home" ? l with { Target = "audio" } : l)));
        var removed = arrows.Apply(d => d.WithLinks(d.Behavior!.Links.Where(l => l.Key != "back-home")));
        Check(created.Behavior!.Links.Count == 4 && retargeted.Behavior!.Links[3].Target == "audio" &&
            removed.Serialize() == audioDoc.Serialize(), "create, retarget, delete arrow");
        Check(arrows.Undo() && arrows.Current.Serialize() == retargeted.Serialize() &&
            arrows.Undo() && arrows.Current.Serialize() == created.Serialize() &&
            arrows.Undo() && arrows.Current.Serialize() == audioDoc.Serialize() && !arrows.CanUndo,
            "each arrow edit is one undo step");

        // Moving a linked layer between screens is one history step and preserves its key, IDs and link.
        string audioOriginal = audioDoc.Serialize();
        var movedHistory = new EditHistory(audioDoc, clock);
        var movedDoc = movedHistory.Apply(d => d.MoveLayerToScreen("open-audio", "audio", 1));
        string movedSerialized = movedDoc.Serialize();
        var movedSnap = movedDoc.Snapshot();
        var allMovedLayers = movedSnap["pages"]!.AsArray()
            .Concat(movedSnap["popups"]!.AsArray())
            .SelectMany(screen => screen!["layers"]!.AsArray())
            .Where(l => l!["key"]!.GetValue<string>() == "open-audio")
            .ToArray();
        var homeLayersAfterMove = movedSnap["pages"]![0]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>());
        var audioLayersAfterMove = movedSnap["pages"]![1]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>());
        var movedLink = movedDoc.Behavior!.Links.Single(l => l.Key == "to-audio");
        Check(allMovedLayers.Length == 1 &&
            !homeLayersAfterMove.Contains("open-audio") &&
            audioLayersAfterMove.SequenceEqual(["open-volume", "open-audio"]) &&
            allMovedLayers[0]!["key"]!.GetValue<string>() == "open-audio" &&
            allMovedLayers[0]!.Id("objectId") == 101 &&
            allMovedLayers[0]!.Id("controlId") == 8101 &&
            movedLink.Source == "open-audio" &&
            movedLink.Target == "audio" &&
            movedDoc.Behavior.Issues.Count == 0,
            "move linked open-audio to Audio keeps key, 101/8101 and to-audio link");
        Check(movedHistory.Undo() && movedHistory.Current.Serialize() == audioOriginal && !movedHistory.CanUndo && movedHistory.CanRedo,
            "undo restores original Audio document after cross-screen move");
        Check(movedHistory.Redo() && movedHistory.Current.Serialize() == movedSerialized && movedHistory.CanUndo && !movedHistory.CanRedo,
            "redo restores moved Audio document after cross-screen move");

        // Try plays on its own session: nothing it does reaches the document or the history.
        var tried = arrows.Current;
        var preview = tried.Behavior!.StartPreview();
        Check(preview.Dispatch("open-audio", ControlEvent.Press) && preview.Dispatch("open-volume", ControlEvent.Press) &&
            arrows.Current == tried && !arrows.CanUndo && arrows.CanRedo, "Try adds no step");

        // PopkaStudio keeps the last 200 steps.
        var many = new EditHistory(linked, clock);
        for (int i = 0; i < 205; i++) many.Apply(d => d.MoveLayer("mute", 1, 0));
        int steps = 0;
        while (many.Undo()) steps++;
        Check(steps == 200 && Rect(many.Current, "mute")[0] == 117, "history keeps the last 200 steps");
        Reject(() => many.EndGesture(), "end without a gesture");
    }

    static void CheckPageMoves(Document home)
    {
        var session = new EditorSession(home, new ManualClock());
        var keys = session.Screens[0].Layers.Select(layer => layer.Key).ToArray();
        var original = home.Serialize();
        session.SelectMany(keys);
        session.Nudge(5, -2);
        var first = session.Document;
        session.Nudge(-2, 7);
        var moved = session.Document;
        // Exercise the ordinary one-layer operation as an independent reference.
        var expected = keys.Aggregate(home, (doc, key) => doc.MoveLayer(key, 3, 5));
        Check(session.Screens[0].Layers.All(layer => Pixels.Read(layer.Data["rect"]!.AsArray()) == layer.Rect) &&
            Document.Read(moved.Serialize()).Serialize() == expected.Serialize(), "full screen move: public views and reopened copy agree with individual moves");
        Check(session.Undo() && !session.CanUndo && session.Document.Serialize() == original &&
            session.Redo() && session.Document.Serialize() == expected.Serialize(), "full screen move: repeated arrows undo and redo together");
        session.Layer(keys[0])!.Data["name"] = "detached";
        Check(moved.MoveLayer(keys[0], 1, 0).Serialize() == expected.MoveLayer(keys[0], 1, 0).Serialize() &&
            home.Serialize() == original && first.Serialize() == keys.Aggregate(home, (doc, key) => doc.MoveLayer(key, 5, -2)).Serialize(),
            "full screen move: a later edit leaves older versions intact");
        var back = new EditorSession(home);
        back.SelectMany(keys);
        back.Nudge(9, 0);
        back.Nudge(-9, 0);
        Check(!back.Edited && back.Document.Serialize() == original && back.Layer(keys[0])!.Rect == new EditorSession(home).Layer(keys[0])!.Rect,
            "full screen move: returning to the starting point is clean");

        var fractional = home.MoveLayers(keys, .125, -.125).MoveLayers(keys, .125, -.125);
        var separate = keys.Aggregate(home, (doc, key) => doc.MoveLayer(key, .125, -.125).MoveLayer(key, .125, -.125));
        Check(fractional.Serialize() == separate.Serialize(), "full screen move: fractional steps are rounded separately");
        try
        {
            fractional.MoveLayers(keys, double.PositiveInfinity, 0);
            Check(false, "an overflowing move must fail immediately");
        }
        catch (OverflowException)
        {
            Check(fractional.Serialize() == separate.Serialize(), "full screen move: overflow leaves the previous step unchanged");
        }
        var two = LargeProject(2, 50);
        var both = new EditorSession(two);
        var top = both.Screens[0].Layers.Select(layer => layer.Key).ToArray();
        var bottom = both.Screens[1].Layers.Select(layer => layer.Key).ToArray();
        var across = two.MoveLayers(top, 2, 0).MoveLayers(bottom, 0, 4);
        var reference = bottom.Aggregate(top.Aggregate(two, (doc, key) => doc.MoveLayer(key, 2, 0)),
            (doc, key) => doc.MoveLayer(key, 0, 4));
        Check(across.Serialize() == reference.Serialize(), "full screen move: switching screens preserves the previous translation");
    }

    static Document Edit(Document document, Action<JsonObject> change)
    {
        var data = document.Snapshot();
        change(data);
        return Document.Read(Envelope(data));
    }

    static IEnumerable<string> PageKeys(Document document) =>
        document.Snapshot()["pages"]![0]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>());

    static JsonNode Layer(Document document, string key) => Layer(document.Snapshot(), key);

    static JsonNode Layer(JsonObject data, string key) =>
        data["pages"]![0]!["layers"]!.AsArray().First(l => l!["key"]!.GetValue<string>() == key)!;

    static int[] Rect(Document document, string key) =>
        Layer(document, key)["rect"]!.AsArray().Select(v => v!.GetValue<int>()).ToArray();

    static string Text(Document document) =>
        Layer(document, "mute")["states"]!["feedback"]!["text"]!.GetValue<string>();
}

using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

// 05-126: a quarter turn and the mirror images. Input → expected result as written in docs/history/05-126-turn-and-flip.md.
internal static partial class Program
{
    static void CheckTurns(Document home)
    {
        string untouched = home.Serialize();
        const LayerTurn right = LayerTurn.Right, across = LayerTurn.FlipHorizontal, down = LayerTurn.FlipVertical;
        PixelRect mute = new(112, 218, 172, 66), volume = new(330, 230, 440, 40);
        string? Direction(EditorSession s) => s.Layer("volume")!.Data["orientation"]?.GetValue<string>();

        // One layer about its own middle: the sides change places
        var one = new EditorSession(home);
        one.Select("mute");
        Check(one.RectOf("mute") == mute && one.RectOf("volume") == volume, "Home: Mute and Volume where the turns start");
        one.TurnSelection(right);
        Check(one.RectOf("mute") == new PixelRect(165, 165, 66, 172), "a quarter turn: 172 × 66 becomes 66 × 172 about the same middle");
        Check(one.Undo() && !one.CanUndo && one.Document.Serialize() == untouched, "a quarter turn is one undo step");

        // Several turn as one picture: what was on the left comes to the top
        var two = new EditorSession(home);
        var ids = Identities(two);
        two.SelectMany(["volume", "mute"]);
        two.TurnSelection(right);
        // The frame 112, 218, 658 × 66 becomes 408, -78, 66 × 658
        Check(two.RectOf("mute") == new PixelRect(408, -78, 66, 172) && two.RectOf("volume") == new PixelRect(422, 140, 40, 440) && Direction(two) == "top-to-bottom",
            "a quarter turn of two: the left one comes to the top, the slider runs down");
        Check(Identities(two).SequenceEqual(ids) && two.RectOf("card") == one.RectOf("card") && two.Selected.Count == 2, "a quarter turn: IDs, the other layers and the selection stay");
        for (int i = 0; i < 3; i++) two.TurnSelection(right);
        Check(two.RectOf("mute") == mute && two.RectOf("volume") == volume && Direction(two) == "left-to-right", "four quarter turns lead back");

        // Half a pixel is dropped, so that nothing leaves the whole pixels and nothing drifts
        var odd = home.WithRect("mute", new(10, 10, 5, 2));
        var once = odd.TurnLayers(["mute"], right);
        var back = Enumerable.Range(0, 3).Aggregate(once, (d, _) => d.TurnLayers(["mute"], right));
        Check(new EditorSession(once).RectOf("mute") == new PixelRect(11, 9, 2, 5) && back.Serialize() == odd.Serialize(), "a side of an odd length: whole pixels, and four turns lead back");

        // The mirror: places inside the common frame, a slider's direction, the side of a text
        var pair = new EditorSession(home);
        pair.SelectMany(["volume", "mute"]);
        pair.TurnSelection(across);
        Check(pair.RectOf("volume") == volume with { X = 112 } && pair.RectOf("mute") == mute with { X = 598 } && Direction(pair) == "right-to-left", "flip horizontal: two layers change sides, the slider runs to the left");
        pair.TurnSelection(across);
        Check(pair.Document.Serialize() == untouched, "flip horizontal twice leads back");
        pair.TurnSelection(down);
        Check(pair.RectOf("volume") == volume with { Y = 232 } && pair.RectOf("mute") == mute with { Y = 218 } && Direction(pair) == "left-to-right", "flip vertical: a slider that runs across keeps its direction");

        string Align(Document d, params LayerTurn[] turns) => Turned(d, turns).Layer("title")!.Data["textAlign"]!.GetValue<string>();
        EditorSession Turned(Document d, LayerTurn[] turns) { var s = new EditorSession(d); s.Select("title"); foreach (var turn in turns) s.TurnSelection(turn); return s; }
        Check(Align(home, across) == "middle-right" && Align(home, across, across) == "middle-left" && Align(home, right) == "middle-left", "a label mirrored stands at its other side, turned it stays level");
        var top = Edited("title", layer => layer["textAlign"] = "top-center");
        Check(Align(top, down) == "bottom-center" && Align(top, across) == "top-center", "flip vertical: a text at the top goes to the bottom");
        var states = Edited("mute", layer => layer["states"]!["feedback"]!["textAlign"] = "bottom-left").TurnLayers(["mute"], across);
        var own = new EditorSession(states).Layer("mute")!.Data["states"]!;
        Check(own["feedback"]!["textAlign"]!.GetValue<string>() == "bottom-right" && own["normal"]!["textAlign"]!.GetValue<string>() == "middle-center", "a button's states are mirrored each by itself");
        var thumb = new EditorSession(Edited("volume", layer => (layer["native"]!["thumbWidth"], layer["native"]!["thumbHeight"]) = (20, 44)).TurnLayers(["volume"], right)).Layer("volume")!.Data["native"]!;
        Check((int)thumb["thumbWidth"]! == 44 && (int)thumb["thumbHeight"]! == 20, "a slider's oblong thumb turns with it");

        // What would look the same: no new document, no undo step
        var still = new EditorSession(home);
        still.Select("card");
        Check(!still.CanTurn(across) && !still.CanTurn(down) && still.CanTurn(right), "a shape by itself has nothing to mirror");
        still.TurnSelection(across);
        Check(!still.CanUndo && ReferenceEquals(home.TurnLayers(["card"], across), home), "a mirror that changes nothing adds no undo step");

        // Where it is not allowed
        still.Lock(["card"], true);
        Check(!still.CanTurn(right) && still.Undo(), "a locked layer is not turned");
        Reject(() => home.LockLayers(["mute"], true).TurnLayers(["mute", "volume"], right), "a turn with a locked layer");
        still.SetMode(EditorMode.Logic);
        Check(!still.CanTurn(right), "Logic: nothing is turned");
        Reject(() => still.TurnSelection(right), "a turn in Logic");
        Reject(() => home.TurnLayers(["mute", "nobody"], right), "a turn with an unknown layer");
        Reject(() => home.TurnLayers([], right), "a turn without layers");
        Check(home.Serialize() == untouched, "turning leaves the source document alone");

        // The command's availability must agree with the actual edit on a dense selection before and after nudging.
        var dense = new EditorSession(LargeProject(3, 1000));
        dense.SelectMany(dense.Screens[0].Layers.Select(layer => layer.Key).ToArray());
        bool MatchesTurn() => new[] { right, across, down }.All(turn =>
            dense.CanTurn(turn) == !ReferenceEquals(dense.Document.TurnLayers(dense.Selected, turn), dense.Document));
        bool denseBefore = MatchesTurn();
        dense.Nudge(1, -1);
        Check(denseBefore && MatchesTurn() && dense.Undo() && MatchesTurn(),
            "turn availability: 1000 selected layers agree with the actual edit after a nudge and undo");

        Document Edited(string key, Action<JsonNode> change)
        {
            var json = JsonNode.Parse(untouched)!;
            change(Find(json, key)!);
            return Document.Read(json.ToJsonString());
        }
        static JsonNode? Find(JsonNode? node, string key) => node switch
        {
            JsonObject one when one["key"]?.GetValueKind() == System.Text.Json.JsonValueKind.String && one["key"]!.GetValue<string>() == key => one,
            JsonObject one => one.Select(field => Find(field.Value, key)).FirstOrDefault(found => found is not null),
            JsonArray list => list.Select(item => Find(item, key)).FirstOrDefault(found => found is not null),
            _ => null
        };
    }
}

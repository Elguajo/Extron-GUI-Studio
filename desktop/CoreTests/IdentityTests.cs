using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Model;

internal static partial class Program
{
    // 02-004: duplicate Mute on Home without taking Volume's IDs or the original's actions.
    static void CheckIdentities(Document home, string dir)
    {
        string before = home.Serialize();
        var copy = home.DuplicateLayer("mute");
        var source = home.Snapshot()["layers"]!.AsArray();
        var layers = copy.Document.Snapshot()["layers"]!.AsArray();
        var mute = layers[3]!;
        Check(home.Serialize() == before && layers.Count == 5 && copy.Key == "mute-2" &&
            mute["key"]!.GetValue<string>() == copy.Key && mute["name"]!.GetValue<string>() == "Mute copy",
            "Mute copy gets a new key next to the original");
        Check(mute.Id("objectId") == 105 && mute.Id("controlId") == 8103,
            "Mute copy skips Volume Object ID 104 and Control ID 8102");
        Check(JsonNode.DeepEquals(layers[2], source[2]) && JsonNode.DeepEquals(layers[4], source[3]) &&
            JsonNode.DeepEquals(mute["states"], source[2]!["states"]), "Mute and Volume keep their identity");
        var second = copy.Document.DuplicateLayer("mute");
        Check(Ids(second.Document).Count(id => id.Key == "mute-3" && id.ObjectId == 106 && id.ControlId == 8104) == 1 &&
            Unique(second.Document), "second copy takes the next free IDs");

        var reopened = Document.Read(second.Document.Serialize());
        Check(Ids(reopened).SequenceEqual(Ids(second.Document)) &&
            JsonNode.DeepEquals(reopened.Snapshot(), second.Document.Snapshot()), "save and reopen keep keys and IDs");
        var linked = home.WithLinks([new("mute-home", "mute", ControlEvent.Press, LinkAction.Navigate, "home")]);
        var linkedCopy = linked.DuplicateLayer("mute");
        var graph = linkedCopy.Document.Behavior!;
        var session = graph.StartPreview();
        Check(graph.Links.SequenceEqual([.. linked.Behavior!.Links, new("link-1", linkedCopy.Key, ControlEvent.Press, LinkAction.Navigate, "home")]) && graph.Issues.Count == 0 &&
            session.Dispatch(linkedCopy.Key, ControlEvent.Press) && session.Dispatch("mute", ControlEvent.Press),
            "a copy runs the original's actions by links of its own");
        Check(Document.Read(linkedCopy.Document.Serialize()).Serialize() == linkedCopy.Document.Serialize(), "copied links survive save and reopen");

        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        var close = audio.DuplicateLayer("close-volume").Document;
        var popup = close.Snapshot()["popups"]![0]!["layers"]!.AsArray();
        Check(popup.Count == 2 && popup[1]!.Id("objectId") == 302 &&
            popup[1]!.Id("controlId") == 8302 && Unique(close) &&
            close.Behavior!.Links.Count == audio.Behavior!.Links.Count + 1 &&
            close.Behavior.Links[^1] is { Source: "close-volume-2", Action: LinkAction.HidePopup, Target: "volume" }, "popup copy stays in its popup and closes it");

        Reject(() => home.DuplicateLayer("missing"), "unknown layer key");
        var full = home.Snapshot();
        var fill = full["layers"]!.AsArray();
        var taken = Ids(home).Select(id => id.ObjectId).ToHashSet();
        for (int id = 1; id <= 65535; id++)
        {
            if (taken.Contains(id)) continue;
            fill.Add(new JsonObject
            {
                ["key"] = $"f{id}", ["kind"] = "shape", ["name"] = "Fill", ["objectId"] = id,
                ["controlId"] = null, ["rect"] = new JsonArray(0, 0, 1, 1)
            });
        }
        var crowded = Document.Read(new JsonObject { ["schema"] = "jilo/1", ["document"] = full }.ToJsonString());
        string snapshot = crowded.Serialize();
        Reject(() => crowded.DuplicateLayer("mute"), "Object ID range 1-65535 exhausted");
        Check(crowded.Serialize() == snapshot, "exhausted range leaves the document unchanged");
    }

    // 02-004: move and reorder like PopkaStudio (front = last, one screen only) without touching identity.
    static void CheckArrangement(Document home, string dir)
    {
        string before = home.Serialize();
        var source = home.Snapshot()["layers"]!.AsArray();
        var front = home.ReorderLayer("mute", "volume", above: true);
        var layers = front.Snapshot()["layers"]!.AsArray();
        Check(home.Serialize() == before && Keys(front).SequenceEqual(["card", "title", "volume", "mute"]) &&
            JsonNode.DeepEquals(layers[3], source[2]) && JsonNode.DeepEquals(layers[2], source[3]),
            "Mute moves in front of Volume with 103/8101 and 104/8102");
        Check(Keys(home.ReorderLayer("mute", "card", above: false)).SequenceEqual(["mute", "card", "title", "volume"]),
            "below the target means behind it");

        var moved = front.MoveLayer("mute", 10, -5);
        var mute = moved.Snapshot()["layers"]![3]!.AsObject();
        var expected = source[2]!.DeepClone().AsObject();
        expected["rect"] = new JsonArray(122, 213, 172, 66);
        Check(JsonNode.DeepEquals(mute, expected) && Keys(moved).SequenceEqual(Keys(front)) &&
            front.Serialize() != moved.Serialize() && JsonNode.DeepEquals(front.Snapshot()["layers"]![3], source[2]),
            "move shifts only Mute's rect to 122,213");

        var reopened = Document.Read(moved.Serialize());
        Check(SameIds(reopened, home) && JsonNode.DeepEquals(reopened.Snapshot(), moved.Snapshot()),
            "moved and reordered Home reopens with the same keys and IDs");
        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        var pair = audio.DuplicateLayer("open-audio").Document;
        var arranged = Document.Read(pair.ReorderLayer("open-audio", "open-audio-2", above: true)
            .MoveLayer("open-audio", 10, -5).MoveLayer("close-volume", -4, 6).Serialize());
        var page = arranged.Snapshot()["pages"]![0]!["layers"]!.AsArray();
        var session = arranged.Behavior!.StartPreview();
        Check(page.Select(l => l!["key"]!.GetValue<string>()).SequenceEqual(["open-audio-2", "open-audio"]) &&
            SameIds(arranged, pair) && arranged.Behavior.Links.SequenceEqual(pair.Behavior!.Links) &&
            arranged.Behavior.Issues.Count == 0 && session.Dispatch("open-audio", ControlEvent.Press) &&
            session.Page == "audio", "version 2 keeps links after move, reorder and reopen");
        Check(arranged.Snapshot()["popups"]![0]!["layers"]![0]!["rect"]!.AsArray()
            .Select(v => v!.GetValue<int>()).SequenceEqual([20, 30, 172, 66]), "popup layer moves inside its popup");

        string audioBefore = audio.Serialize();
        Reject(() => home.MoveLayer("missing", 1, 1), "move of unknown layer");
        Reject(() => home.ReorderLayer("missing", "mute", true), "reorder of unknown layer");
        Reject(() => home.ReorderLayer("mute", "home", true), "page is not a reorder target");
        Reject(() => home.ReorderLayer("mute", "mute", true), "reorder relative to itself");
        Reject(() => audio.ReorderLayer("open-audio", "open-volume", true), "target on another page");
        Reject(() => audio.ReorderLayer("close-volume", "open-audio", false), "target outside the popup");
        Check(home.Serialize() == before && audio.Serialize() == audioBefore, "rejected arrangement leaves documents unchanged");
    }

    // 02-004: GUI Designer moves a control between a page and a popup by Cut → Paste (keep IDs the same):
    // Control ID, name and coordinates stay. The core also keeps the key and Object ID, so links follow the layer.
    static void CheckScreenMove(Document home)
    {
        var data = home.WithLinks([new("mute-home", "mute", ControlEvent.Press, LinkAction.Navigate, "home")]).Snapshot();
        data["popups"]!.AsArray().Add(new JsonObject
        {
            ["page"] = new JsonObject { ["key"] = "mixer", ["name"] = "Mixer" },
            ["layers"] = new JsonArray()
        });
        var linked = Document.Read(new JsonObject { ["schema"] = "jilo/4", ["document"] = data }.ToJsonString());
        string before = linked.Serialize();
        var moved = Document.Read(linked.MoveLayerToScreen("mute", "mixer", 0).Serialize());
        var after = moved.Snapshot();
        var page = after["pages"]![0]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>());
        var popup = after["popups"]![0]!["layers"]!.AsArray();
        Check(linked.Serialize() == before && page.SequenceEqual(["card", "title", "volume"]) && popup.Count == 1 &&
            JsonNode.DeepEquals(popup[0], home.Snapshot()["layers"]![2]) && SameIds(moved, linked),
            "Mute moves from Home to a popup with key, 103/8101, name and rect");
        var session = moved.Behavior!.StartPreview();
        Check(moved.Behavior.Links.SequenceEqual(linked.Behavior!.Links) && moved.Behavior.Issues.Count == 0 &&
            !session.Dispatch("mute", ControlEvent.Press), "links follow the moved layer; Home no longer owns Mute");

        var audio = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "audio-v2.json")));
        var back = Document.Read(audio.MoveLayerToScreen("close-volume", "audio", 1).Serialize());
        var audioPage = back.Snapshot()["pages"]![1]!["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>());
        var preview = back.Behavior!.StartPreview();
        Check(audioPage.SequenceEqual(["open-volume", "close-volume"]) &&
            back.Snapshot()["popups"]![0]!["layers"]!.AsArray().Count == 0 && SameIds(back, audio) &&
            preview.Dispatch("open-audio", ControlEvent.Press) && preview.Dispatch("close-volume", ControlEvent.Release),
            "popup button moves to the Audio page and runs its action there");
        Check(Keys(home.MoveLayerToScreen("mute", "home", 3)).SequenceEqual(["card", "title", "volume", "mute"]) &&
            Keys(home.MoveLayerToScreen("mute", "home", 2)).SequenceEqual(Keys(home)),
            "version 1 index is the final place on its only page");

        string audioBefore = audio.Serialize();
        Reject(() => audio.MoveLayerToScreen("missing", "audio", 0), "screen move of unknown layer");
        Reject(() => audio.MoveLayerToScreen("open-audio", "missing", 0), "unknown target screen");
        Reject(() => audio.MoveLayerToScreen("open-audio", "open-volume", 0), "layer is not a target screen");
        Reject(() => audio.MoveLayerToScreen("open-audio", "audio", 2), "index past the end of the target");
        Reject(() => audio.MoveLayerToScreen("open-audio", "volume", -1), "negative index");
        Reject(() => home.MoveLayerToScreen("mute", "home", 4), "index counts the page without the moved layer");
        Check(audio.Serialize() == audioBefore, "rejected screen move leaves the document unchanged");
    }

    static IEnumerable<string> Keys(Document document) =>
        document.Snapshot()["layers"]!.AsArray().Select(l => l!["key"]!.GetValue<string>());

    static bool SameIds(Document left, Document right) =>
        Ids(left).OrderBy(id => id.Key, StringComparer.Ordinal)
            .SequenceEqual(Ids(right).OrderBy(id => id.Key, StringComparer.Ordinal));

    sealed record Identity(string Key, int? ObjectId, int? ControlId);

    static List<Identity> Ids(Document document)
    {
        var data = document.Snapshot();
        List<JsonObject> screens = document.Behavior is null
            ? [data]
            : data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Append(data["offline"]).OfType<JsonObject>().ToList();
        var ids = new List<Identity>();
        foreach (var screen in screens)
            foreach (var node in new[] { screen["page"] }.Concat(screen["layers"]!.AsArray()))
                ids.Add(new(node!["key"]!.GetValue<string>(), node.FindId("objectId"),
                    node.FindId("controlId")));
        return ids;
    }

    static bool Unique(Document document)
    {
        var data = document.Snapshot();
        IEnumerable<JsonObject> screens = document.Behavior is null ? [data]
            : data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Append(data["offline"]).OfType<JsonObject>();
        var elements = screens.SelectMany(screen => screen["layers"]!.AsArray().Prepend(screen["page"])).Select(node => node!.AsObject()).ToList();
        // The numbers of every integration, each kind on its own
        var numbers = (from element in elements
                       from one in element["integrations"] as JsonObject ?? []
                       from id in one.Value!["ids"] as JsonObject ?? []
                       where id.Value is JsonValue value && value.TryGetValue(out int _)
                       select (one.Key, id.Key, id.Value!.GetValue<int>())).ToList();
        return elements.Select(element => element["key"]!.GetValue<string>()).Distinct().Count() == elements.Count && numbers.Distinct().Count() == numbers.Count;
    }
}

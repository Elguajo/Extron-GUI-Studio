using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Export;

internal static partial class Program
{
    // 02-004: duplicate Mute on Home without taking Volume's IDs or the original's actions.
    static void CheckIdentities(StudioDocument home, string dir)
    {
        string before = home.Serialize();
        var copy = home.DuplicateLayer("mute");
        var source = home.Snapshot()["layers"]!.AsArray();
        var layers = copy.Document.Snapshot()["layers"]!.AsArray();
        var mute = layers[3]!;
        Check(home.Serialize() == before && layers.Count == 5 && copy.Key == "mute-2" &&
            mute["key"]!.GetValue<string>() == copy.Key && mute["name"]!.GetValue<string>() == "Mute copy",
            "Mute copy gets a new key next to the original");
        Check(mute["objectId"]!.GetValue<int>() == 105 && mute["controlId"]!.GetValue<int>() == 8103,
            "Mute copy skips Volume Object ID 104 and Control ID 8102");
        Check(JsonNode.DeepEquals(layers[2], source[2]) && JsonNode.DeepEquals(layers[4], source[3]) &&
            JsonNode.DeepEquals(mute["states"], source[2]!["states"]), "Mute and Volume keep their identity");
        var second = copy.Document.DuplicateLayer("mute");
        Check(Ids(second.Document).Count(id => id.Key == "mute-3" && id.ObjectId == 106 && id.ControlId == 8104) == 1 &&
            Unique(second.Document), "second copy takes the next free IDs");

        var reopened = StudioDocument.Read(second.Document.Serialize());
        Check(Ids(reopened).SequenceEqual(Ids(second.Document)) &&
            JsonNode.DeepEquals(reopened.Snapshot(), second.Document.Snapshot()), "save and reopen keep keys and IDs");
        string package = Path.Combine(dir, "duplicate.exui");
        StudioExporter.ExportExui(copy.Document, package);
        Check(File.Exists(package), "EXUI/5 accepts the copy");

        var linked = home.WithLinks([new("mute-home", "mute", ControlEvent.Press, StudioAction.Navigate, "home")]);
        var linkedCopy = linked.DuplicateLayer("mute");
        var graph = linkedCopy.Document.Behavior!;
        var session = graph.StartPreview();
        Check(graph.Links.SequenceEqual(linked.Behavior!.Links) && graph.Issues.Count == 0 &&
            !session.Dispatch(linkedCopy.Key, ControlEvent.Press) && session.Dispatch("mute", ControlEvent.Press),
            "copy does not run the original's actions");

        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        var close = audio.DuplicateLayer("close-volume").Document;
        var popup = close.Snapshot()["popups"]![0]!["layers"]!.AsArray();
        Check(popup.Count == 2 && popup[1]!["objectId"]!.GetValue<int>() == 302 &&
            popup[1]!["controlId"]!.GetValue<int>() == 8302 && Unique(close) &&
            close.Behavior!.Links.SequenceEqual(audio.Behavior!.Links), "popup copy stays in its popup");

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
        var crowded = StudioDocument.Read(new JsonObject { ["schema"] = "extron-studio/1", ["document"] = full }.ToJsonString());
        string snapshot = crowded.Serialize();
        Reject(() => crowded.DuplicateLayer("mute"), "Object ID range 1-65535 exhausted");
        Check(crowded.Serialize() == snapshot, "exhausted range leaves the document unchanged");
    }

    sealed record Identity(string Key, int ObjectId, int? ControlId);

    static List<Identity> Ids(StudioDocument document)
    {
        var data = document.Snapshot();
        List<JsonObject> screens = document.Behavior is null
            ? [data]
            : data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Select(s => s!.AsObject()).ToList();
        var ids = new List<Identity>();
        foreach (var screen in screens)
            foreach (var node in new[] { screen["page"] }.Concat(screen["layers"]!.AsArray()))
                ids.Add(new(node!["key"]!.GetValue<string>(), node["objectId"]!.GetValue<int>(),
                    node["controlId"]?.GetValue<int>()));
        return ids;
    }

    static bool Unique(StudioDocument document)
    {
        var ids = Ids(document);
        var controls = ids.Where(id => id.ControlId != null).Select(id => id.ControlId).ToList();
        return ids.Select(id => id.Key).Distinct().Count() == ids.Count &&
            ids.Select(id => id.ObjectId).Distinct().Count() == ids.Count && controls.Distinct().Count() == controls.Count;
    }
}

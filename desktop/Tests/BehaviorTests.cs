using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
#if !COMMUNITY
using Extron.Studio.Export;
#endif

internal static partial class Program
{
    static void CheckBehavior(StudioDocument legacy, string dir)
    {
        var upgraded = legacy.WithLinks([new("back", "mute", ControlEvent.Press, StudioAction.Navigate, "home")]);
        Check(legacy.Behavior == null && upgraded.Behavior!.Issues.Count == 0 &&
            JsonNode.DeepEquals(upgraded.Snapshot()["pages"]![0]!["layers"], legacy.Snapshot()["layers"]),
            "adding links preserves Home and leaves original intact");

        var path = Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json");
        var envelope = JsonNode.Parse(File.ReadAllText(path))!;
        var data = envelope["document"]!;
        var button = data["pages"]![0]!["layers"]![0]!;
        button["name"] = "Sound";
        button["rect"]![0] = 222;
        data["pages"]![1]!["page"]!["name"] = "Mix";
        var before = StudioDocument.Read(envelope.ToJsonString()).Serialize();
        var document = StudioDocument.Read(before);
        var graph = document.Behavior!;
        var session = graph.StartPreview();
        Check(session.Page == "home" && !session.Dispatch("open-volume", ControlEvent.Press) &&
            !session.Dispatch("open-audio", ControlEvent.Release), "inactive controls and unrelated events ignored");
        Check(session.Dispatch("open-audio", ControlEvent.Press) && session.Page == "audio",
            "rename, move, save and reopen preserve navigation");
        Check(session.Dispatch("open-volume", ControlEvent.Press) && session.Popup == "volume" &&
            !session.Dispatch("open-volume", ControlEvent.Press), "modal volume popup");
        Check(!session.Dispatch("close-volume", ControlEvent.Press) &&
            session.Dispatch("close-volume", ControlEvent.Release) && session.Popup == null &&
            session.Page == "audio", "release closes popup on Audio");
        Check(document.Serialize() == before && graph.StartPreview().Page == "home", "preview is isolated");
        var chained = document.WithLinks([graph.Links[0],
            graph.Links[1] with { Source = "open-audio" }]).Behavior!.StartPreview();
        chained.Dispatch("open-audio", ControlEvent.Press);
        Check(chained.Page == "audio" && chained.Popup == "volume", "actions run in link order");

#if !COMMUNITY
        string output = Path.Combine(dir, "interactive.exui");
        Reject(() => StudioExporter.ExportExui(document, output), "no lossy interactive export");
        Check(!File.Exists(output), "interactive output absent");
#endif
        Reject(() => document.WithLinks([graph.Links[0], graph.Links[0]]), "duplicate link key");
        var wrong = document.WithLinks([graph.Links[0] with { Target = "volume" }]);
        Check(wrong.Behavior!.Issues.Single().Field == "target", "navigation requires a page");

        Reject(() => StudioDocument.Read(before.Replace("showPopup", "navigate, showPopup")), "unknown action");
        Reject(() => StudioDocument.Read(before.Replace("release", "hold")), "unknown event");
        Reject(() => StudioDocument.Read(before.Replace("open-volume", "open-audio")), "ambiguous button key");
        data["popups"]!.AsArray().Clear();
        var broken = StudioDocument.Read(envelope.ToJsonString());
        var issues = StudioDocument.Read(broken.Serialize()).Behavior!.Issues;
        Check(issues.Contains(new("show-volume", "target", "volume")) &&
            issues.Contains(new("hide-volume", "source", "close-volume")), "deleted endpoints diagnosed after reopen");
        bool blocked = false;
        try { broken.Behavior!.StartPreview(); }
        catch (InvalidOperationException) { blocked = true; }
        Check(blocked && broken.WithLinks([graph.Links[0]]).Behavior!.StartPreview().Page == "home", "repair enables preview");
    }
}

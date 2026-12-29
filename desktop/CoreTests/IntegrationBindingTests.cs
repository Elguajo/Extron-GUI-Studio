using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

internal static partial class Program
{
    static void CheckBindingCreation()
    {
        var old = Document.Create("wide", "Room");
        var data = JsonNode.Parse("""{"channel":7,"private":{"raw":[true,null]}}""")!.AsObject();
        Reject(() => old.AddBinding("vendor", 1, "entry", "page-1", data), "bindings: no implicit conversion of version 4");
        var legacy = JsonNode.Parse(old.Serialize())!;
        legacy["document"]!["integrations"] = JsonNode.Parse("""{"vendor":{"bindingFormat":"private"}}""");
        var incompatible = Document.Read(legacy.ToJsonString());
        Reject(() => incompatible.AsJilo5(), "bindings: legacy format collision is caught before editing a converted copy");
        Check(incompatible.Bindings.Count == 0 && JsonNode.DeepEquals(JsonNode.Parse(incompatible.Serialize()), legacy),
            "bindings: a failed conversion leaves version 4 data unchanged");
        var v5 = old.AsJilo5();
        var added = v5.AddLayer("page-1", "button", new PixelRect(0, 0, 100, 40));
        var bound = added.Document.AddBinding("vendor", 1, "entry", added.Key, data)
            .AddBinding("other", 2, "entry", "page-1", data);
        data["channel"] = 99;
        Check(bound.Bindings.Count == 2 && bound.Bindings.All(b => !b.Missing) && added.Document.Bindings.Count == 0 &&
            bound.Snapshot()["integrations"]!["vendor"]!["bindings"]![0]!["data"]!["channel"]!.GetValue<int>() == 7,
            "bindings: vendor-local keys and isolated payloads for a layer and a screen");
        Reject(() => bound.AddBinding("vendor", 1, "entry", added.Key, data), "bindings: duplicate on create");
        Reject(() => bound.AddBinding("vendor", 2, "new", added.Key, data), "bindings: refuse implicit vendor upgrade");
        Reject(() => bound.AddBinding("vendor", 1, "new", "missing", data), "bindings: a new target must exist");
        var deleted = Document.Read(bound.DeleteLayer(added.Key).Serialize());
        var fresh = deleted.AddLayer("page-1", "button", new PixelRect(10, 10, 100, 40));
        Check(added.Key == "button-1" && fresh.Key != added.Key && fresh.Document.Bindings.Single(b => b.Integration == "vendor").Missing,
            "bindings: a new button cannot capture a missing target after reopening");
        var released = deleted.WithoutBinding("vendor", "entry").AddLayer("page-1", "button", new PixelRect(10, 10, 100, 40));
        Check(released.Key == added.Key, "bindings: removing the last reference releases its key");
        var wire = JsonNode.Parse(bound.Serialize())!;
        wire["integrations"]!["vendor"]!["bindings"]![0]!["target"] = "page-2";
        var orphan = Document.Read(wire.ToJsonString());
        Check(orphan.AddPage("Next").Key != "page-2", "bindings: a newly created screen cannot capture a missing target");
    }

    // 05-116: versioned third-party bindings and opaque payloads share the same project.
    static void CheckIntegrationBindings(string root)
    {
        var fixture = JsonNode.Parse(ComponentInstanceFixture)!;
        fixture["integrations"] = JsonNode.Parse("""
            {
              "vendor-x": {
                "version": 199,
                "bindingFormat": "jilo/bindings-1",
                "bindings": [
                  { "key": "mute", "target": "open-audio", "data": { "command": "mute", "nested": [1, 2.5, null, { "flag": true }] } },
                  { "key": "return", "target": "audio-home", "data": { "command": "return" } }
                ],
                "future": { "keep": ["value", null] }
              },
              "legacy": { "version": "uninterpreted", "bindings": [1, "unknown"], "note": "keep" }
            }
            """);
        var integrations = fixture["integrations"]!;
        string path = Path.Combine(root, "Bindings.jilo");
        string copyPath = Path.Combine(root, "Bindings-copy.jilo");
        File.WriteAllText(path, fixture.ToJsonString());
        byte[] original = File.ReadAllBytes(path);
        using var file = ProjectFile.Open(path);
        var doc = file.Saved;
        Reject(() => doc.AddBinding("legacy", 1, "mute", "open-audio", new JsonObject()),
            "bindings: adding a binding cannot replace an opaque vendor section");
        var binding = doc.Bindings.Single(b => b.Key == "mute");
        Check(doc.Bindings.Count == 2 && binding.Integration == "vendor-x" && binding.Version == 199 &&
            binding.Target == "open-audio" && !binding.Missing && ProjectFile.Peek(path).Bindings.Count == 2,
            "bindings: both known bindings are read; the arbitrary legacy section remains opaque");
        Check(JsonNode.DeepEquals(doc.Snapshot()["integrations"], integrations), "bindings: original payloads and unrecognized vendor fields are preserved");
        var duplicated = doc.DuplicateLayer("open-audio");
        Check(duplicated.Document.Bindings.Count == 2 && duplicated.Document.Bindings.All(b => b.Target != duplicated.Key) &&
            JsonNode.DeepEquals(duplicated.Document.Snapshot()["integrations"], integrations), "bindings: duplicating a target creates no hardware binding");
        var history = new EditHistory(doc);
        history.Apply(d => d.DeleteLayer("open-audio"));
        Check(history.Current.Bindings.Single(b => b.Key == "mute").Missing &&
            JsonNode.DeepEquals(history.Current.Snapshot()["integrations"], integrations), "bindings: deletion keeps an unresolved binding and its payload");
        Check(history.Undo() && !history.Current.Bindings.Single(b => b.Key == "mute").Missing &&
            history.Redo() && history.Current.Bindings.Single(b => b.Key == "mute").Missing, "bindings: undo/redo restores and removes the target consistently");
        Reject(() => history.Apply(d => d.WithBindingTarget("vendor-x", "mute", "missing")), "bindings: explicit rebinding to a missing target is refused");
        history.Apply(d => d.WithBindingTarget("vendor-x", "mute", "audio-home"));
        Check(history.Current.Bindings.Single(b => b.Key == "mute") is { Target: "audio-home", Missing: false }, "bindings: rebind an unresolved binding to a live target");
        var repaired = history.Current;
        var expected = integrations.DeepClone();
        expected["vendor-x"]!["bindings"]![0]!["target"] = "audio-home";
        Check(JsonNode.DeepEquals(repaired.Snapshot()["integrations"], expected), "bindings: rebinding changes only the target, never payload or opaque data");
        history.Apply(d => d.WithoutBinding("vendor-x", "mute"));
        var removedExpected = expected.DeepClone();
        removedExpected["vendor-x"]!["bindings"]!.AsArray().RemoveAt(0);
        Check(history.Current.Bindings.Count == 1 && JsonNode.DeepEquals(history.Current.Snapshot()["integrations"], removedExpected),
            "bindings: explicit deletion removes only the requested binding");
        Check(history.Undo() && JsonNode.DeepEquals(history.Current.Snapshot()["integrations"], expected) &&
            history.Redo() && history.Current.Bindings.Count == 1 && history.Undo(), "bindings: explicit deletion can be undone and redone");
        file.SaveCopy(repaired, copyPath).Dispose();
        Check(File.ReadAllBytes(path).SequenceEqual(original) && JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(copyPath))!["integrations"], expected),
            "bindings: save copy preserves the original and keeps all integration fields at the root");
        using (var reopened = ProjectFile.Open(copyPath))
            Check(reopened.Saved.Bindings.Single(b => b.Key == "mute") is { Target: "audio-home", Missing: false } &&
                JsonNode.DeepEquals(reopened.Saved.Snapshot()["integrations"], expected), "bindings: reopening the copy reconstructs binding views from the stored payload");
        string draftPath = Path.Combine(root, "Bindings-draft.jilo");
        using (var draft = ProjectFile.Create(draftPath, doc)) draft.KeepDraft(doc.DeleteLayer("open-audio"));
        using (var recovery = ProjectFile.Open(draftPath))
        {
            var recovered = recovery.Recovered.Single().Document;
            Check(recovered.Bindings.Single(b => b.Key == "mute").Missing && JsonNode.DeepEquals(recovered.Snapshot()["integrations"], integrations),
                "bindings: draft recovery keeps unresolved bindings and the vendor payload");
            recovery.Save(recovered);
            recovery.DiscardRecovered();
        }
        Check(ProjectFile.Peek(draftPath).Bindings.Single(b => b.Key == "mute").Missing, "bindings: saving a recovered draft keeps its missing target visible");

        void Invalid(Action<JsonNode> mutate, string message)
        {
            var broken = fixture.DeepClone();
            mutate(broken["integrations"]!);
            string brokenPath = Path.Combine(root, "Invalid-bindings.jilo");
            File.WriteAllText(brokenPath, broken.ToJsonString());
            byte[] bytes = File.ReadAllBytes(brokenPath);
            Reject(() => ProjectFile.Open(brokenPath).Dispose(), message);
            Reject(() => ProjectFile.Peek(brokenPath), message + " via Peek");
            Check(File.ReadAllBytes(brokenPath).SequenceEqual(bytes), message + " leaves the original untouched");
        }
        Invalid(i => i["vendor-x"]!["bindingFormat"] = "jilo/bindings-99", "bindings: unknown binding format");
        Invalid(i => i["vendor-x"]!["version"] = 0, "bindings: zero vendor version");
        Invalid(i => i["vendor-x"]!["version"] = -1, "bindings: negative vendor version");
        Invalid(i => i["vendor-x"]!["version"] = 1.5, "bindings: nonintegral vendor version");
        Invalid(i => i["vendor-x"]!["version"] = "1", "bindings: string vendor version");
        Invalid(i => i["vendor-x"]!["bindings"]![1]!["key"] = "mute", "bindings: duplicate binding key in the same integration");
        Invalid(i => i["vendor-x"]!["bindings"]![0]!["key"] = "", "bindings: empty binding key");
        Invalid(i => i["vendor-x"]!["bindings"]![0]!["key"] = "bad key", "bindings: invalid binding key");
        Invalid(i => i["vendor-x"]!["bindings"]![0]!["target"] = "", "bindings: empty target key");
        Invalid(i => i["vendor-x"]!["bindings"]![0]!["target"] = "bad key", "bindings: invalid target key");
        Invalid(i => i["vendor-x"]!["bindings"]![0]!["data"] = new JsonArray(), "bindings: invalid payload kind");
        Invalid(i => i["bad name"] = i["vendor-x"]!.DeepClone(), "bindings: invalid integration name");
    }
}

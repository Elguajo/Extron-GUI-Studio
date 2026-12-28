using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

// 05-116, stage 05, step 11: the supported JSON jilo/5 subset, through the project file.
internal static partial class Program
{
    static void CheckProjectV5(string root)
    {
        const string fixture = """
            {
              "schema": "jilo/5",
              "metadata": { "id": "room-1", "name": "Room", "author": "Team", "description": "Navigation" },
              "document": {
                "canvas": { "width": 1366, "height": 768 },
                "startPage": "home",
                "pages": [
                  { "page": { "key": "home", "name": "Home" }, "layers": [
                    { "key": "open-audio", "name": "Audio", "kind": "button", "rect": [112.25, 80, 160, 48],
                      "states": {
                        "normal": { "name": "Normal", "text": "Audio", "image": "icon" },
                        "feedback": { "name": "Feedback", "text": "Audio" },
                        "pressed": { "name": "Pressed", "text": "Audio" }
                      }, "integrations": { "acme": { "note": "button" } }
                    }
                  ] },
                  { "page": { "key": "audio", "name": "Audio" }, "layers": [
                    { "key": "audio-home", "name": "Home", "kind": "button", "rect": [112.25, 80, 160, 48],
                      "states": {
                        "normal": { "name": "Normal", "text": "Home" },
                        "feedback": { "name": "Feedback", "text": "Home" },
                        "pressed": { "name": "Pressed", "text": "Home" }
                      }
                    }
                  ] }
                ],
                "popups": [],
                "links": [
                  { "key": "to-audio", "source": "open-audio", "event": "press", "action": "navigate", "target": "audio" },
                  { "key": "to-home", "source": "audio-home", "event": "press", "action": "navigate", "target": "home" }
                ]
              },
              "library": { "assets": [{ "key": "icon", "file": "assets/icon.png", "resourceName": "Icon.png" }], "components": [] },
              "editor": { "layout": { "home": { "x": 0, "y": 0 }, "audio": { "x": 2000, "y": 100 } } },
              "integrations": { "acme": { "room": "B-12", "list": [1, 2.5, null] } }
            }
            """;
        string path = Path.Combine(root, "Room-v5.jilo"), copyPath = Path.Combine(root, "Room-v5-copy.jilo");
        File.WriteAllText(path, fixture);
        byte[] original = File.ReadAllBytes(path);
        var expected = JsonNode.Parse(fixture)!;
        var peek = ProjectFile.Peek(path);
        using var file = ProjectFile.Open(path);
        Check(file.Saved.Serialize() == peek.Serialize() && file.Saved.Name == "Room" && file.Saved.Size == new CanvasSize(1366, 768),
            "jilo/5: Open and Peek read the metadata name and canvas");
        var snapshot = file.Saved.Snapshot();
        Check(JsonNode.DeepEquals(snapshot["resources"], expected["library"]!["assets"]) &&
            JsonNode.DeepEquals(snapshot["integrations"], expected["integrations"]) &&
            JsonNode.DeepEquals(snapshot["links"], expected["document"]!["links"]),
            "jilo/5: assets, transitions and unknown project integrations are visible to the document");
        Check(file.Saved.ScreenPlaces()["audio"] == new ScreenPlace(2000, 100) && new EditorSession(file.Saved).RectOf("open-audio").X == 112.25,
            "jilo/5: editor layout and fractional layer coordinates are read");
        var edited = file.Saved.MoveLayer("open-audio", 0.5, 0).WithName("Room edited");
        file.SaveCopy(edited, copyPath).Dispose();
        Check(File.ReadAllBytes(path).SequenceEqual(original), "jilo/5: opening, editing and saving a copy leave the original unchanged");
        var written = JsonNode.Parse(File.ReadAllText(copyPath))!;
        Check(written["schema"]!.GetValue<string>() == "jilo/5" && written["metadata"]!["name"]!.GetValue<string>() == "Room edited" &&
            written["metadata"]!["id"]!.GetValue<string>() == "room-1" && written["metadata"]!["author"]!.GetValue<string>() == "Team" &&
            written["metadata"]!["description"]!.GetValue<string>() == "Navigation",
            "jilo/5: the copy keeps its schema and metadata");
        var document = written["document"]!;
        Check(document["name"] is null && document["resources"] is null && document["integrations"] is null && document["pages"]![1]!["page"]!["place"] is null &&
            JsonNode.DeepEquals(written["library"]!["assets"], expected["library"]!["assets"]) &&
            JsonNode.DeepEquals(written["editor"]!["layout"], expected["editor"]!["layout"]) &&
            JsonNode.DeepEquals(written["integrations"], expected["integrations"]) &&
            JsonNode.DeepEquals(document["links"], expected["document"]!["links"]) &&
            JsonNode.DeepEquals(document["pages"]![0]!["layers"]![0]!["integrations"], expected["document"]!["pages"]![0]!["layers"]![0]!["integrations"]),
            "jilo/5: the copy keeps assets, layout, transitions and integration data in their agreed locations");
        using var reopened = ProjectFile.Open(copyPath);
        Check(new EditorSession(reopened.Saved).RectOf("open-audio").X == 112.75 && new EditorSession(reopened.Saved).RectOf("audio-home").X == 112.25 &&
            reopened.Saved.Name == "Room edited" && reopened.Saved.ScreenPlaces()["audio"] == new ScreenPlace(2000, 100) &&
            JsonNode.DeepEquals(reopened.Saved.Snapshot()["links"], snapshot["links"]), "jilo/5: reopened copy keeps the edit, other button and both transitions");
        var unsupported = expected.DeepClone();
        unsupported["library"]!["components"] = JsonNode.Parse("""[{"key":"nav-button","kind":"button"}]""");
        string unsupportedPath = Path.Combine(root, "components-v5.jilo");
        File.WriteAllText(unsupportedPath, unsupported.ToJsonString());
        byte[] unsupportedBytes = File.ReadAllBytes(unsupportedPath);
        Reject(() => ProjectFile.Open(unsupportedPath).Dispose(), "jilo/5: nonempty unsupported components are refused");
        Reject(() => ProjectFile.Peek(unsupportedPath), "jilo/5: Peek refuses the same unsupported components");
        Check(File.ReadAllBytes(unsupportedPath).SequenceEqual(unsupportedBytes), "jilo/5: a rejected project is untouched");
        var dangling = expected.DeepClone();
        dangling["document"]!["pages"]![0]!["layers"]![0]!["component"] = "missing";
        Reject(() => Document.Read(dangling.ToJsonString()), "jilo/5: refuse unresolved component instances");
        var badLayout = expected.DeepClone();
        badLayout["editor"]!["layout"]!["missing"] = JsonNode.Parse("""{"x":0,"y":0}""");
        Reject(() => Document.Read(badLayout.ToJsonString()), "jilo/5: refuse placement of an unknown screen");

        string draftPath = Path.Combine(root, "Draft-v5.jilo");
        using (var draft = ProjectFile.Create(draftPath, peek)) draft.KeepDraft(edited);
        using (var recovery = ProjectFile.Open(draftPath))
        {
            var recovered = recovery.Recovered.Single().Document;
            Check(JsonNode.DeepEquals(JsonNode.Parse(recovered.Serialize()), written),
                "jilo/5: recovered changes include metadata, resources, placement and links");
            recovery.Save(recovered);
            recovery.DiscardRecovered();
        }
        Check(ProjectFile.Peek(draftPath).Serialize() == edited.Serialize(), "jilo/5: save in place after recovery");

        var source = Document.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Versions", "groups-v2.jilo")));
        string migrated = Path.Combine(root, "Groups-v5.jilo");
        using (ProjectFile.Create(migrated, source.AsJilo5())) { }
        Check(JsonNode.DeepEquals(ProjectFile.Peek(migrated).Snapshot(), source.Snapshot()) &&
            JsonNode.Parse(source.Serialize())!["schema"]!.ToString() == "jilo/4" &&
            JsonNode.Parse(File.ReadAllText(migrated))!["schema"]!.ToString() == "jilo/5",
            "jilo/5: explicit conversion of a grouped project keeps all values and leaves source format alone");
    }
}

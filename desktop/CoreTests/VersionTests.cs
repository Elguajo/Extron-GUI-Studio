using System.IO;
using System.Text.Json.Nodes;
using Editor.Core.Editing;
using Editor.Core.Model;

// 05-008, step 6, and 05-085, step 11: files of every format version open, and a copy saved by this editor keeps what they hold.
internal static partial class Program
{
    static void CheckVersions(string root)
    {
        string dir = Directory.CreateDirectory(Path.Combine(root, "versions")).FullName;
        var expected = new (string File, string Ids)[]
        {
            ("home-no-envelope.json", HomeIds), ("home-v1.json", HomeIds),
            ("audio-v2.json", AudioIds),
            ("canvas-v3.json", AudioIds),
            // JSON under the .jilo extension, as releases 0.3.6 to 0.4.0 wrote it; it must open after the container becomes a ZIP
            ("audio-v2.jilo", AudioIds), ("canvas-v3.jilo", AudioIds), ("groups-v2.jilo", GroupIds),
            // The same projects as Extron GUI Studio wrote them
            ("home-studio-no-envelope.json", HomeIds), ("home-studio-1.json", HomeIds), ("audio-studio-2.json", AudioIds), ("canvas-studio-3.json", AudioIds),
            ("audio-studio-2.sgdl", AudioIds), ("canvas-studio-3.sgdl", AudioIds), ("groups-studio-2.sgdl", GroupIds)
        };
        string samples = Path.Combine(AppContext.BaseDirectory, "Versions");
        Check(Directory.GetFiles(samples).Select(Path.GetFileName).Order().SequenceEqual(expected.Select(e => e.File).Order()),
            "every sample of an older format is checked");
        foreach (var (file, ids) in expected)
        {
            string path = Path.Combine(dir, file), copy = Path.Combine(dir, "copy-" + file);
            File.Copy(Path.Combine(samples, file), path);
            byte[] bytes = File.ReadAllBytes(path);
            string first, whole;
            using (var old = ProjectFile.Open(path))
            {
                first = Holds(old.Saved);
                whole = old.Saved.Serialize();
                old.SaveCopy(old.Saved, copy).Dispose();
                Check(JsonNode.Parse(File.ReadAllText(copy))!["schema"]!.GetValue<string>() == "jilo/4", $"{file} still saves as jilo/4");
                var converted = Document.Read(old.Saved.AsJilo5().Serialize());
                Check(JsonNode.DeepEquals(old.Saved.Snapshot(), converted.Snapshot()),
                    $"{file} keeps the whole document when explicitly converted to jilo/5");
            }
            Check(first == ids && ProjectFile.Open(copy).Use(f => (Holds(f.Saved), f.Saved.Serialize())) == (ids, whole) && File.ReadAllBytes(path).SequenceEqual(bytes),
                $"{file} opens; its copy keeps IDs, links and every value, the original is untouched");
        }
        foreach (string file in Directory.GetFiles(samples, "*.jilo"))
            Check(File.ReadAllBytes(file)[0] == (byte)'{' && JsonNode.Parse(File.ReadAllText(file))!["schema"]!.ToString().StartsWith("jilo/"), $"{Path.GetFileName(file)} is JSON, not a ZIP");
        var grouped = new EditorSession(ProjectFile.Open(Path.Combine(dir, "copy-groups-v2.jilo")).Use(f => f.Saved)).Screens.SelectMany(screen => screen.Layers).ToList();
        Check(grouped.Count(layer => layer.Group is not null) == 2 && grouped.Count(layer => layer.Locked) == 1 && grouped.Count(layer => layer.Hidden) == 1, "a group, a lock and a hidden layer survive the copy");

        // Version 3 is version 2 with a size in place of the preset; both become version 4, and with the preset they are the same project
        var sized = Document.Read(File.ReadAllText(Path.Combine(samples, "canvas-v3.json")));
        var paneled = sized.WithPreset("landscape");
        Check(sized.Preset is null && sized.Size == new CanvasSize(1366, 768) && sized.Serialize().StartsWith("""{"schema":"jilo/4","document":{"canvas":{""") &&
            paneled.Serialize() == Document.Read(File.ReadAllText(Path.Combine(samples, "audio-v2.json"))).Serialize(), "a canvas of its own size, given a preset, is the same project as with the preset from the start");
        string text = sized.Serialize();
        foreach (var (from, to) in new[] { ("1366", "0"), ("1366", "10001"), ("1366", "12.5"), ("\"width\":1366,", ""), ("jilo/4", "jilo/3"), ("\"canvas\":{", "\"profile\":\"landscape\",\"canvas\":{") })
            Reject(() => Document.Read(text.Replace(from, to)), $"own canvas with {(to.Length == 0 ? "no width" : to)}");

        // A file from a later editor: said plainly, and left alone
        string newer = Path.Combine(dir, "newer.studio.json");
        File.WriteAllText(newer, """{"schema":"jilo/6","document":{}}""");
        string? said = null;
        try { ProjectFile.Open(newer).Dispose(); }
        catch (InvalidDataException ex) { said = ex.Message; }
        Check(said?.Contains("newer version of the editor") == true && File.ReadAllText(newer).Contains("jilo/6"), $"a newer format is refused with the reason ({said})");
    }

    const string AudioIds = "home=100/- open-audio=101/8101 audio=200/- open-volume=201/8201 volume=300/- close-volume=301/8301 " +
        "to-audio:open-audio:Press:Navigate:audio show-volume:open-volume:Press:ShowPopup:volume hide-volume:close-volume:Release:HidePopup:volume";

    const string GroupIds = "home=100/- open-audio=101/8101 audio=200/- open-volume=201/8201 label-1=1/- slider-1=2/1 shape-1=3/- volume=300/- close-volume=301/8301 " +
        "to-audio:open-audio:Press:Navigate:audio show-volume:open-volume:Press:ShowPopup:volume hide-volume:close-volume:Release:HidePopup:volume";

    const string HomeIds = "home=100/- card=101/- title=102/- mute=103/8101 volume=104/8102";

    // Every Object ID and Control ID with its key, then the links
    static string Holds(Document document)
    {
        var data = document.Snapshot();
        var screens = document.Behavior is null ? [data]
            : data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Append(data["offline"]).OfType<JsonObject>();
        var ids = screens.SelectMany(s => s["layers"]!.AsArray().Prepend(s["page"])).Select(n => $"{n!["key"]}={n.FindId("objectId")?.ToString() ?? "-"}/{n.FindId("controlId")?.ToString() ?? "-"}");
        var links = document.Behavior?.Links.Select(l => $"{l.Key}:{l.Source}:{l.Event}:{l.Action}:{l.Target}") ?? [];
        return string.Join(' ', ids.Concat(links));
    }
}

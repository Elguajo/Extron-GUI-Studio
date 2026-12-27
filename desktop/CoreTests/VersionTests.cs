using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;

// 05-008, step 6, and 05-085, step 11: files of every format version open, and a copy saved by this Studio keeps what they hold.
internal static partial class Program
{
    static void CheckVersions(string root)
    {
        string dir = Directory.CreateDirectory(Path.Combine(root, "versions")).FullName;
        var expected = new (string File, string Ids)[]
        {
            ("home-no-envelope.json", HomeIds), ("home-studio-1.json", HomeIds),
            ("audio-studio-2.json", AudioIds),
            ("canvas-studio-3.json", AudioIds),
            // JSON under the .sgdl extension, as releases 0.3.6 to 0.4.0 wrote it; it must open after the container becomes a ZIP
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
            }
            Check(first == ids && ProjectFile.Open(copy).Use(f => (Holds(f.Saved), f.Saved.Serialize())) == (ids, whole) && File.ReadAllBytes(path).SequenceEqual(bytes),
                $"{file} opens; its copy keeps IDs, links and every value, the original is untouched");
        }
        foreach (string file in Directory.GetFiles(samples, "*.sgdl"))
            Check(File.ReadAllBytes(file)[0] == (byte)'{' && JsonNode.Parse(File.ReadAllText(file))!["schema"]!.ToString().StartsWith("extron-studio/"), $"{Path.GetFileName(file)} is JSON, not a ZIP");
        var grouped = new EditorSession(ProjectFile.Open(Path.Combine(dir, "copy-groups-studio-2.sgdl")).Use(f => f.Saved)).Screens.SelectMany(screen => screen.Layers).ToList();
        Check(grouped.Count(layer => layer.Group is not null) == 2 && grouped.Count(layer => layer.Locked) == 1 && grouped.Count(layer => layer.Hidden) == 1, "a group, a lock and a hidden layer survive the copy");

        // Version 3 is version 2 with a size in place of the touch panel; with one the project is version 2 again
        var sized = StudioDocument.Read(File.ReadAllText(Path.Combine(samples, "canvas-studio-3.json")));
        var paneled = sized.WithPanel("tlp-pro-1025m");
        Check(sized.Profile is null && sized.Size == new PanelSize(1366, 768) && File.ReadAllText(Path.Combine(dir, "copy-canvas-studio-3.json")) == File.ReadAllText(Path.Combine(samples, "canvas-studio-3.json")).ReplaceLineEndings("\n") &&
            paneled.Serialize() == StudioDocument.Read(File.ReadAllText(Path.Combine(samples, "audio-studio-2.json"))).Serialize(), "a canvas of its own size is version 3, with a touch panel the same project is version 2");
        string text = sized.Serialize();
        foreach (var (from, to) in new[] { ("1366", "0"), ("1366", "10001"), ("1366", "12.5"), ("\"width\":1366,", ""), ("studio/3", "studio/2"), ("\"canvas\":{", "\"profile\":\"tlp-pro-1025m\",\"canvas\":{") })
            Reject(() => StudioDocument.Read(text.Replace(from, to)), $"version 3 with {(to.Length == 0 ? "no width" : to)}");

        // A file from a later Studio: said plainly, and left alone
        string newer = Path.Combine(dir, "newer.studio.json");
        File.WriteAllText(newer, """{"schema":"extron-studio/4","document":{}}""");
        string? said = null;
        try { ProjectFile.Open(newer).Dispose(); }
        catch (InvalidDataException ex) { said = ex.Message; }
        Check(said?.Contains("newer version of Studio") == true && File.ReadAllText(newer).Contains("studio/4"), $"a newer format is refused with the reason ({said})");
    }

    const string AudioIds = "home=100/- open-audio=101/8101 audio=200/- open-volume=201/8201 volume=300/- close-volume=301/8301 offline=65535/- " +
        "to-audio:open-audio:Press:Navigate:audio show-volume:open-volume:Press:ShowPopup:volume hide-volume:close-volume:Release:HidePopup:volume";

    const string GroupIds = "home=100/- open-audio=101/8101 audio=200/- open-volume=201/8201 label-1=1/- slider-1=2/1 shape-1=3/- volume=300/- close-volume=301/8301 offline=65535/- " +
        "to-audio:open-audio:Press:Navigate:audio show-volume:open-volume:Press:ShowPopup:volume hide-volume:close-volume:Release:HidePopup:volume";

    const string HomeIds = "home=100/- card=101/- title=102/- mute=103/8101 volume=104/8102";

    // Every Object ID and Control ID with its key, then the links
    static string Holds(StudioDocument document)
    {
        var data = document.Snapshot();
        var screens = document.Behavior is null ? [data]
            : data["pages"]!.AsArray().Concat(data["popups"]!.AsArray()).Append(data["offline"]).Select(s => s!.AsObject());
        var ids = screens.SelectMany(s => s["layers"]!.AsArray().Prepend(s["page"])).Select(n => $"{n!["key"]}={n["objectId"]}/{n["controlId"]?.ToString() ?? "-"}");
        var links = document.Behavior?.Links.Select(l => $"{l.Key}:{l.Source}:{l.Event}:{l.Action}:{l.Target}") ?? [];
        return string.Join(' ', ids.Concat(links));
    }
}

using System.IO;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using Extron.Studio.Export;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Generation;
using ExtronStudio.Gdl.Nrbf;

internal static partial class Program
{
    // ProjectGCP of the prototype GUI Designer opened, verified 0/0, saved and reopened (E-012, E-014).
    const string PrototypePayloadSha = "5A5F756CF5F18310F4B378D7A7DDA3DE15217B331D310F5E7CA93A633DB7F984";
    static readonly Guid FixedId = new("0b4c4a8e-1f2d-4c3b-9a5e-6d7f8091a2b3");

    // 04-015: StudioDocument → HomeSpec → HomeGenerator.CreateFile without ExporterKit, donors or external processes.
    static void CheckNativeExport(StudioDocument home, string dir)
    {
        var kitSetting = Environment.GetEnvironmentVariable(ExporterKit.Variable);
        Environment.SetEnvironmentVariable(ExporterKit.Variable, Path.Combine(dir, "no-kit")); // prove the path needs no kit
        try { RunNativeExport(home, dir); }
        finally { Environment.SetEnvironmentVariable(ExporterKit.Variable, kitSetting); }
    }

    static void RunNativeExport(StudioDocument home, string dir)
    {
        string before = home.Serialize();
        var sample = HomeSpec.Load(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));
        var prototype = NativeHomeExport.CreateFile(home, HomeGenerator.PrototypeProjectId);
        Check(prototype.AsSpan().SequenceEqual(HomeGenerator.CreateFile(sample, HomeGenerator.PrototypeProjectId)) &&
            Convert.ToHexString(SHA256.HashData(GdlFile.Load(prototype).Archive.ProjectEntry.ReadData(GdlLimits.Default))) == PrototypePayloadSha,
            "Home document gives the prototype project GUI Designer accepted");

        string a = ProjectId(NativeHomeExport.CreateFile(home)), b = ProjectId(NativeHomeExport.CreateFile(home));
        Check(a != b && Guid.TryParseExact(a, "D", out var ga) && ga != HomeGenerator.PrototypeProjectId &&
            ProjectId(NativeHomeExport.CreateFile(home, FixedId)) == FixedId.ToString("D"),
            "every export gets a new project GUID unless one is given");

        var baseFile = NativeHomeExport.CreateFile(home, FixedId);
        var controls = Controls(baseFile);
        Check(controls.Select(c => c.Name).SequenceEqual(["Card", "Title", "Mute", "Volume"]) &&
            controls.Select(c => c.ObjectId).SequenceEqual([101, 102, 103, 104]) &&
            controls.Select(c => c.ControlId).SequenceEqual([0, 0, 8101, 8102]) &&
            controls.Select(c => c.Z).SequenceEqual([0, 1, 2, 3]),
            "page holds Card, Title, Mute, Volume with Object IDs, Control IDs and order");
        Check(controls.Select(c => c.Rect).SequenceEqual(
            [[72, 64, 800, 320], [112, 108, 390, 56], [112, 218, 172, 66], [330, 230, 440, 40]], new RectComparer()) &&
            controls.All(c => c.CopiesAgree), "geometry in all four copies");
        var mute = controls[2];
        Check(mute.States.SequenceEqual([("Normal", "Mute", "#284266"), ("Feedback", "Muted", "#9E223D"), ("Pressed", "Mute", "#3B5780")]),
            "Mute keeps Normal, Feedback and Pressed with texts and fills");
        Check(controls[3].Range == (0, 100), "Volume range 0–100");

        // Edit 1: the editor's own move command, 1 pixel right. Only the four X copies of Mute may change.
        var moved = home.MoveLayer("mute", 1, 0);
        var movedDiff = Diff(baseFile, NativeHomeExport.CreateFile(moved, FixedId));
        Check(movedDiff.Count == 4 && movedDiff.All(d => d.Path.Contains("[Mute]") && d.Path.EndsWith("leftField") && d.Before == "112" && d.After == "113"),
            $"Mute X +1 changes only its four X copies ({string.Join("; ", movedDiff.Take(5))})");
        Check(Controls(NativeHomeExport.CreateFile(moved, FixedId))[2].Rect.SequenceEqual([113, 218, 172, 66]), "moved Mute exported from memory");

        // Edit 2: Normal text of Mute in a separate copy (no editor command for text yet).
        var data = home.Snapshot();
        data["layers"]![2]!["states"]!["normal"]!["text"] = "Silence";
        var renamed = StudioDocument.Read(data.ToJsonString());
        var textDiff = Diff(baseFile, NativeHomeExport.CreateFile(renamed, FixedId));
        Check(textDiff.Count == 1 && textDiff[0].Path.Contains("[Mute]") && textDiff[0].Path.Contains("Normal") &&
            textDiff[0].Path.EndsWith("textField") && textDiff[0].Before == "Mute" && textDiff[0].After == "Silence",
            $"Mute Normal text changes only that text ({string.Join("; ", textDiff.Take(5))})");
        Check(home.Serialize() == before, "source document unchanged by the edits and exports");

        // Data the generator cannot carry is refused, and no file appears.
        void Refuse(StudioDocument document, string why)
        {
            string target = Path.Combine(dir, $"refused-{Guid.NewGuid():N}.gdl");
            Reject(() => NativeHomeExport.ExportGdl(document, target), why);
            Check(!File.Exists(target) && Directory.GetFiles(dir, "*.tmp").Length == 0, $"no file after: {why}");
        }
        StudioDocument Edited(Action<JsonObject> edit) { var d = home.Snapshot(); edit(d); return StudioDocument.Read(d.ToJsonString()); }
        Refuse(home.WithLinks([new("back", "mute", ControlEvent.Press, StudioAction.Navigate, "home")]), "Studio/2 links are not dropped");
        Refuse(Edited(d => d["layers"]![1]!["textAlign"] = "middle-center"), "label alignment the generator cannot write");
        Refuse(Edited(d => d["layers"]![2]!["font"]!["bold"] = true), "bold font");
        Refuse(Edited(d => d["layers"]![3]!["opacity"] = 0.5), "unknown layer member");
        Refuse(Edited(d => d["layers"]![3]!["controlId"] = 8101), "duplicate Control ID");
        Refuse(Edited(d => d["profile"] = "tlp-pro-300m-portrait"), "other panel profile");
        Refuse(home.MoveLayer("volume", 900, 0), "control outside the page");
        Refuse(Edited(d => d["layers"]!.AsArray().Add(d["layers"]![2]!.DeepClone())), "second button");

        // Writing: a new file only; an existing file and a failed move leave no partial or temporary file.
        string output = Path.Combine(dir, "Home-native.gdl");
        var result = NativeHomeExport.ExportGdl(home, output);
        Check(File.Exists(output) && result.Sha256 == Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(output))) &&
            ProjectId(File.ReadAllBytes(output)) == result.ProjectId.ToString("D"), "GDL written, read back, hash and GUID reported");
        var existing = File.ReadAllBytes(output);
        Reject(() => NativeHomeExport.ExportGdl(moved, output), "native GDL overwrite");
        Check(File.ReadAllBytes(output).AsSpan().SequenceEqual(existing), "existing GDL unchanged");
        string busy = Path.Combine(dir, "busy.gdl");
        Directory.CreateDirectory(busy);
        Reject(() => NativeHomeExport.ExportGdl(home, busy), "target taken by a folder");
        Check(Directory.Exists(busy) && Directory.GetFiles(dir, "*.tmp").Length == 0, "no temporary file left");

        SaveEvidence(home, moved, renamed);
    }

    // EXTRON_STUDIO_NATIVE_OUT=<folder>: keep the three files for the GUI Designer check (never overwrites).
    static void SaveEvidence(StudioDocument home, StudioDocument moved, StudioDocument renamed)
    {
        var folder = Environment.GetEnvironmentVariable("EXTRON_STUDIO_NATIVE_OUT");
        if (string.IsNullOrWhiteSpace(folder)) return;
        Directory.CreateDirectory(folder);
        foreach (var (name, document) in new[] { ("Home", home), ("Home-mute-x113", moved), ("Home-mute-text", renamed) })
        {
            var r = NativeHomeExport.ExportGdl(document, Path.Combine(folder, name + ".gdl"));
            Console.WriteLine($"SAVED {r.Path} {r.ProjectId} {r.Sha256}");
        }
    }

    sealed record NativeControl(string Name, int ObjectId, int ControlId, int Z, int[] Rect, bool CopiesAgree,
        List<(string Name, string Text, string Fill)> States, (double Min, double Max)? Range);

    sealed class RectComparer : IEqualityComparer<int[]>
    {
        public bool Equals(int[]? x, int[]? y) => x!.SequenceEqual(y!);
        public int GetHashCode(int[] obj) => obj.Length;
    }

    static string ProjectId(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        return doc.String(doc.Root["idField"])!;
    }

    static object Primitive(NrbfDocument doc, NrbfValue value) => doc.Resolve(value) switch
    {
        NrbfPrimitive p => p.Value,
        NrbfPrimitiveTyped t => t.Value.Value,
        NrbfString s => s.Value,
        var v => throw new InvalidDataException($"expected a value, found {v}"),
    };

    static IEnumerable<NrbfClass> Items(NrbfDocument doc, NrbfValue list) =>
        doc.Array(doc.Class(list)!["_items"])!.Items!.Select(doc.Resolve).OfType<NrbfClass>()
            .Take(Convert.ToInt32(Primitive(doc, doc.Class(list)!["_size"])));

    static List<NativeControl> Controls(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        var page = Items(doc, doc.Root["pagesField"]).Single();
        return Items(doc, page["controlsField"]).Select(c =>
        {
            int Int(string member) => Convert.ToInt32(Primitive(doc, c[member]));
            int[] Rect(string prefix) => [Int(prefix + "leftField"), Int(prefix + "topField"), Int(prefix + "widthField"), Int(prefix + "heightField")];
            var rects = new[] { "", "PBControl+", "PBControlBase+", "PBDrawObject+" }.Select(Rect).ToList();
            var states = Items(doc, doc.Class(c["PBControlBase+statesField"])!["mItems"]).Select(s =>
            {
                var fill = doc.Class(doc.Class(s["borderFillColorField"])!["valueField"])!;
                long argb = Convert.ToInt64(Primitive(doc, fill["value"]));
                return (doc.String(s["nameField"])!, doc.String(s["textField"])!, $"#{argb & 0xFFFFFF:X6}");
            }).ToList();
            (double, double)? range = c.Has("minValueField")
                ? (Convert.ToDouble(Primitive(doc, c["minValueField"])), Convert.ToDouble(Primitive(doc, c["maxValueField"]))) : null;
            return new NativeControl(doc.String(c["PBControlBase+nameField"])!, Int("PBControlBase+idField"), Int("PBControlBase+userIdField"),
                Int("PBControl+zOrderField"), rects[0], rects.All(r => r.SequenceEqual(rects[0])), states, range);
        }).ToList();
    }

    sealed record FieldChange(string Path, string Before, string After)
    {
        public override string ToString() => $"{Path}: {Before} → {After}";
    }

    // Every primitive and string reachable from the project root, by member path; controls and states named.
    static Dictionary<string, string> Flatten(byte[] file)
    {
        var doc = GdlFile.Load(file).Project;
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var seen = new HashSet<int>();
        void Visit(NrbfValue value, string path)
        {
            var resolved = doc.Resolve(value);
            switch (resolved)
            {
                case NrbfPrimitive p: values[path] = Convert.ToString(p.Value, System.Globalization.CultureInfo.InvariantCulture)!; break;
                case NrbfPrimitiveTyped t: values[path] = Convert.ToString(t.Value.Value, System.Globalization.CultureInfo.InvariantCulture)!; break;
                case NrbfString s: values[path] = s.Value; break;
                case NrbfArray a when seen.Add(a.Id):
                    if (a.PrimitiveData is { } bytes) values[path] = Convert.ToHexString(bytes);
                    for (int i = 0; a.Items is { } items && i < items.Count; i++) Visit(items[i], $"{path}[{i}]");
                    break;
                case NrbfClass c when seen.Add(c.Id):
                    string label = c.Has("PBControlBase+nameField") || c.Has("nameField")
                        ? $"[{doc.String(c.Has("PBControlBase+nameField") ? c["PBControlBase+nameField"] : c["nameField"])}]" : "";
                    for (int i = 0; i < c.Values.Length; i++) Visit(c.Values[i], $"{path}{label}.{c.Metadata.MemberNames[i]}");
                    break;
            }
        }
        Visit(doc.Root, "project");
        return values;
    }

    static List<FieldChange> Diff(byte[] before, byte[] after)
    {
        var a = Flatten(before);
        var b = Flatten(after);
        return a.Keys.Union(b.Keys).Where(k => !a.TryGetValue(k, out var x) || !b.TryGetValue(k, out var y) || x != y)
            .Select(k => new FieldChange(k, a.GetValueOrDefault(k, "∅"), b.GetValueOrDefault(k, "∅"))).ToList();
    }
}

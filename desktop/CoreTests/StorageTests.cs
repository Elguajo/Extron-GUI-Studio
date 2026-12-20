using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;

internal static partial class Program
{
    // 03-002: the project file like PopkaStudio's save_project (revision check, temporary file, replace), with the
    // fixes from audit 02-001: a conflict or a failed write keeps the local version, nothing is lost silently.
    static void CheckStorage(StudioDocument home, string root)
    {
        string dir = Directory.CreateDirectory(Path.Combine(root, "storage")).FullName;
        string path = Path.Combine(dir, "Home.studio.json");

        // Save and reopen: the same document; opening writes nothing and is not a change.
        using (var created = ProjectFile.Create(path, home))
            Check(created.Saved == home && !created.IsModified(home), "new project file holds Home");
        Reject(() => ProjectFile.Create(path, home), "existing project is not overwritten");
        byte[] bytes = File.ReadAllBytes(path);
        var window = ProjectFile.Open(path);
        Check(window.Saved.Serialize() == home.Serialize() && window.Recovered.Count == 0 &&
            !window.IsModified(window.Saved), "reopened Home is the same document");
        Check(File.ReadAllBytes(path).SequenceEqual(bytes) && Leftovers(dir).Count == 0,
            "opening writes nothing and leaves no temporary file");
        string text = File.ReadAllText(path);
        Check(!text.Contains('\r') && text.EndsWith("}\n") && text.Contains("\"rect\": [112, 218, 172, 66]"),
            "project text: LF, one line per number array");

        // Moving Mute changes one line, the rect.
        var moved = window.Saved.MoveLayer("mute", 10, -5);
        Check(window.IsModified(moved), "an edit marks the project modified");
        string revision = window.Revision;
        window.Save(moved);
        var changed = ChangedLines(text, File.ReadAllText(path));
        Check(changed.Count == 1 && changed[0].Contains("\"rect\": [122, 213, 172, 66]") &&
            window.Revision != revision && !window.IsModified(moved), "moving Mute changes only the rect line");
        string afterMove = File.ReadAllText(path);
        window.Save(moved);
        Check(File.ReadAllText(path) == afterMove && Leftovers(dir).Count == 0, "saving without a change writes nothing");

        // Undo does not roll back the revision: the revision is the file's content.
        var history = new EditHistory(moved);
        history.Apply(d => d.MoveLayer("mute", 5, 0));
        window.Save(history.Current);
        string second = window.Revision;
        history.Undo();
        window.Save(history.Current);
        Check(window.Revision != second && File.ReadAllText(path) == afterMove && window.Revision == ProjectFile.Open(path).Use(f => f.Revision),
            "undo then save writes the earlier content under its own revision");

        // Two windows: the later save is refused with the other version; the local one stays and saves as a copy.
        var a = ProjectFile.Open(path);
        var b = ProjectFile.Open(path);
        var fromA = a.Saved.MoveLayer("volume", 0, 20);
        var fromB = b.Saved.DeleteLayer("title");
        a.Save(fromA);
        ProjectConflictException? conflict = null;
        try { b.Save(fromB); }
        catch (ProjectConflictException ex) { conflict = ex; }
        Check(conflict != null && conflict.Disk.Serialize() == fromA.Serialize() &&
            ProjectFile.Open(path).Use(f => f.Saved.Serialize()) == fromA.Serialize() && b.IsModified(fromB),
            "second window is refused with the first window's version");
        string copyPath = Path.Combine(dir, "Home (copy).studio.json");
        using (var copy = b.SaveCopy(fromB, copyPath))
            Check(copy.Saved.Serialize() == fromB.Serialize() && StudioDocument.Read(File.ReadAllText(copyPath)).Serialize() == fromB.Serialize() &&
                ProjectFile.Open(path).Use(f => f.Saved.Serialize()) == fromA.Serialize(), "local version saved as a copy");
        Reject(() => b.SaveCopy(fromB, copyPath), "copy does not overwrite a file");
        a.Dispose();
        b.Dispose();

        // A file outside Studio changed it (Git, a text editor): the next save is refused too.
        var c = ProjectFile.Open(path);
        File.WriteAllText(path, File.ReadAllText(path).Replace("Room Audio", "Room Sound"));
        Reject(() => c.Save(c.Saved.MoveLayer("card", 1, 1)), "external change is a conflict");
        c.DiscardDraft();
        c.Dispose();

        // A failed write keeps the old file and the local version, and says why.
        var d = ProjectFile.Open(path);
        string kept = File.ReadAllText(path);
        var local = d.Saved.MoveLayer("mute", 0, 7);
        // Only Windows refuses to replace a file another program holds open
        if (OperatingSystem.IsWindows())
        {
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                Reject(() => d.Save(local), "write to a busy file fails with the reason");
            Check(File.ReadAllText(path) == kept && Leftovers(dir).Count == 1 && Leftovers(dir)[0].EndsWith(".draft"),
                "failed write leaves the old file and a draft, no temporary file");
        }
        d.Save(local);
        Check(StudioDocument.Read(File.ReadAllText(path)).Serialize() == local.Serialize() && Leftovers(dir).Count == 0,
            "next save succeeds and removes the draft");

        // Recovery: a draft of a window that is gone is offered; a live window's draft is not.
        var edit = local.MoveLayer("card", 3, 3);
        d.KeepDraft(edit);
        using (var other = ProjectFile.Open(path))
            Check(other.Recovered.Count == 0, "a live window's draft is not offered");
        d.Dispose();
        var reopened = ProjectFile.Open(path);
        Check(reopened.Recovered.Count == 1 && reopened.Recovered[0].Document.Serialize() == edit.Serialize() &&
            !reopened.Recovered[0].Stale && reopened.Saved.Serialize() == local.Serialize(), "after a crash the last state is offered");
        reopened.DiscardRecovered();
        reopened.Dispose();
        Check(ProjectFile.Open(path).Use(f => f.Recovered.Count) == 0 && Leftovers(dir).Count == 0, "discarded draft is gone");
        string dead = Path.Combine(dir, ".Home.studio.json.dead.owner");
        File.WriteAllText(dead, "");
        Check(ProjectFile.Open(path).Use(f => !File.Exists(dead)), "owner file left by a killed process is removed");

        var e = ProjectFile.Open(path);
        e.KeepDraft(e.Saved.MoveLayer("title", 1, 0));
        e.Dispose();
        File.WriteAllText(path, File.ReadAllText(path).Replace("Room Sound", "Room Mix"));
        using (var later = ProjectFile.Open(path))
        {
            Check(later.Recovered.Single().Stale, "a draft older than the file is marked stale");
            later.DiscardRecovered();
        }

        // Studio/2 with links round-trips through the file.
        var audio = StudioDocument.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Audio.studio.json")));
        string audioPath = Path.Combine(dir, "Audio.studio.json");
        using (ProjectFile.Create(audioPath, audio)) { }
        Check(ProjectFile.Open(audioPath).Use(f => f.Saved.Serialize()) == audio.Serialize(), "Studio/2 with links survives the file");
        File.WriteAllText(Path.Combine(dir, "Broken.studio.json"), "{\"schema\":\"extron-studio/99\",\"document\":{}}");
        Reject(() => ProjectFile.Open(Path.Combine(dir, "Broken.studio.json")), "unknown version is not opened");
    }

    // 03-003: 200 undo steps of a large project stay within 100 MB (866 MB when every step was a live document).
    static void CheckHistoryMemory()
    {
        var large = LargeProject(pages: 50, perPage: 60);
        long before = GC.GetTotalMemory(true);
        var history = new EditHistory(large);
        var clock = Stopwatch.StartNew();
        for (int i = 0; i < 200; i++) history.Apply(doc => doc.MoveLayer("p1-l1", 1, 0));
        double edit = clock.Elapsed.TotalMilliseconds / 200;
        long after = GC.GetTotalMemory(true);
        double mb = (after - before) / 1048576.0;
        clock.Restart();
        for (int i = 0; i < 10; i++) history.Undo();
        double undo = clock.Elapsed.TotalMilliseconds / 10;
        Console.WriteLine($"MEASURE 3000 layers, 200 steps: {mb:F0} MB, {edit:F1} ms per edit, {undo:F1} ms per undo, " +
            $"{large.Serialize().Length / 1024} KB per document");
        Check(mb < 100 && Rect(history.Current, "p1-l1")[0] == Rect(large, "p1-l1")[0] + 190,
            "200 steps of 3000 layers stay under 100 MB and undo still works");
        GC.KeepAlive(history);
    }

    static StudioDocument LargeProject(int pages, int perPage)
    {
        var template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Samples", "Home.json"));
        var layers = JsonNode.Parse(template)!["layers"]!.AsArray();
        var data = StudioDocument.Create("tlp-pro-1025m", "Large").Snapshot();
        var list = data["pages"]!.AsArray();
        list.Clear();
        int objectId = 1, controlId = 1;
        for (int p = 1; p <= pages; p++)
        {
            var screen = new JsonArray();
            for (int l = 1; l <= perPage; l++)
            {
                var layer = layers[l % layers.Count]!.DeepClone().AsObject();
                layer["key"] = $"p{p}-l{l}";
                // Different names, texts and places, as in a real project, so compression is not flattered.
                layer["name"] = $"{layer["name"]} {p}.{l}";
                layer["rect"]![0] = (l * 37 + p * 11) % 1000;
                layer["rect"]![1] = (l * 53 + p * 7) % 600;
                if (layer["text"] is not null) layer["text"] = $"Zone {p} label {l}";
                foreach (var state in layer["states"]?.AsObject() ?? new JsonObject())
                    state.Value!["text"] = $"{state.Key} {p}.{l}";
                layer["objectId"] = objectId++;
                if (layer["controlId"] is not null) layer["controlId"] = controlId++;
                screen.Add(layer);
            }
            list.Add(new JsonObject
            {
                ["page"] = new JsonObject { ["key"] = $"p{p}", ["name"] = $"Page {p}", ["objectId"] = objectId++ },
                ["layers"] = screen
            });
        }
        data["startPage"] = "p1";
        return StudioDocument.Read(Envelope(data));
    }

    static List<string> ChangedLines(string before, string after)
    {
        var left = before.Split('\n');
        var right = after.Split('\n');
        return left.Length != right.Length ? ["line count changed"] : right.Where((line, i) => line != left[i]).ToList();
    }

    static List<string> Leftovers(string dir) =>
        Directory.GetFiles(dir).Select(Path.GetFileName).Where(name => !name!.EndsWith(".studio.json") && !name.EndsWith(".owner")).Select(n => n!).ToList();

    static T Use<T>(this ProjectFile file, Func<ProjectFile, T> read)
    {
        using (file) return read(file);
    }
}

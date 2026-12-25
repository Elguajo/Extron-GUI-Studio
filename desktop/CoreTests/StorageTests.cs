using System.Diagnostics;
using System.IO;
using System.Text.Json.Nodes;
using Extron.Studio.Core;

internal static partial class Program
{
    // 05-074: a copy and another name from the home page
    static void CheckFileNames(StudioDocument home, string dir)
    {
        string At(string name) => Path.Combine(dir, name);
        string hall = At("Hall.sgdl"), older = At("Hall.studio.json");
        ProjectFile.Create(hall, home).Dispose();
        ProjectFile.Create(older, home).Dispose();
        Check(ProjectFile.Title(older) == "Hall" && ProjectFile.Beside(older, " Bar ") == At("Bar.studio.json") && ProjectFile.Beside(hall, "Bar.SGDL") == At("Bar.sgdl") && ProjectFile.Beside(hall, "v1.2") == At("v1.2.sgdl"),
            "file name: keeps its folder and ending, an ending typed by hand is not doubled");
        NameProblem Problem(string name, bool copy = false) => ProjectFile.Problem(hall, name, copy);
        Check(Problem("  ") == NameProblem.Empty && Problem(".sgdl") == NameProblem.Empty && Problem("a/b") == NameProblem.Characters && Problem("a\tb") == NameProblem.Characters && Problem("con") == NameProblem.Characters && Problem("Com1.old") == NameProblem.Characters,
            "file name: what Windows does not take is said before the file is touched");
        Check(Problem("Hall") == NameProblem.None && Problem("hall") == NameProblem.None && Problem("Hall", copy: true) == NameProblem.Taken && Problem("Console") == NameProblem.None, "file name: its own one is taken only for a copy");

        // A copy is the file byte for byte, a damaged one too
        Check(ProjectFile.FreeName(hall, "Hall copy") == "Hall copy", "copy: the first free name");
        ProjectFile.Copy(hall, At("Hall copy.sgdl"));
        Check(File.ReadAllBytes(At("Hall copy.sgdl")).SequenceEqual(File.ReadAllBytes(hall)) && ProjectFile.FreeName(hall, "Hall copy") == "Hall copy 2" && Problem("hall copy") == NameProblem.Taken, "copy: the same bytes, the next one gets a number");
        Reject(() => ProjectFile.Copy(hall, older), "copy: never over a file");
        var moved = home.MoveLayer("mute", 10, 0);
        ProjectFile.Copy(hall, At("Now.sgdl"), moved);
        Check(ProjectFile.Peek(At("Now.sgdl")).Serialize() == moved.Serialize() && ProjectFile.Peek(hall).Serialize() == home.Serialize(), "copy: of the project as its window shows it, the file stays");

        // A project no window holds, with the draft of one that crashed
        string left = At(".Hall.sgdl.abc.draft");
        using (var file = ProjectFile.Open(hall)) { file.KeepDraft(moved); File.Move(Directory.GetFiles(dir, ".Hall.sgdl.*.draft").Single(), left); }
        Reject(() => ProjectFile.Rename(hall, At("Now.sgdl")), "rename: never over a file");
        Check(File.Exists(hall) && File.Exists(left), "rename: refused, everything stays");
        using (ProjectFile.Open(hall)) Reject(() => ProjectFile.Rename(hall, At("Bar.sgdl")), "rename: not while another window has it open");
        ProjectFile.Rename(hall, At("Bar.sgdl"));
        Check(!File.Exists(hall) && !File.Exists(left) && ProjectFile.Open(At("Bar.sgdl")).Use(f => f.Recovered.Single().Document.Serialize() == moved.Serialize()), "rename: the draft of a crash goes along and is still offered");

        // The project a window holds: its edits, its drafts and its next save go on under the new name
        using (var held = ProjectFile.Open(At("Bar.sgdl")))
        {
            held.KeepDraft(moved);
            Reject(() => held.Rename(older), "rename: a held project never goes over a file either");
            using (ProjectFile.Open(At("Bar.sgdl"))) Reject(() => held.Rename(At("Lobby.sgdl")), "rename: not while a second window has it open");
            Check(held.Path == At("Bar.sgdl") && Directory.GetFiles(dir, ".Lobby*").Length == 0, "rename: refused, the project keeps its name and leaves nothing beside the other");
            held.Rename(At("Lobby.sgdl"));
            held.Rename(At("lobby.sgdl"));
            Check(held.Path == At("lobby.sgdl") && Directory.GetFiles(dir, "*.sgdl").Select(Path.GetFileName).Contains("lobby.sgdl") && Directory.GetFiles(dir, ".Bar.sgdl.*").Length == 0, "rename: another case of the letters is another name");
            Reject(() => ProjectFile.Rename(held.Path, At("Taken away.sgdl")), "rename: it is still held");
            held.DiscardRecovered();
            held.Save(moved);
            Check(ProjectFile.Peek(held.Path).Serialize() == moved.Serialize(), "rename: the next save goes to the new name");
        }
        Check(Directory.GetFiles(dir, ".*").Length == 0, "rename: nothing is left beside the files");
    }

    // 03-002: the project file like PopkaStudio's save_project (revision check, temporary file, replace), with the
    // fixes from audit 02-001: a conflict or a failed write keeps the local version, nothing is lost silently.
    static void CheckStorage(StudioDocument home, string root)
    {
        CheckFileNames(home, Directory.CreateDirectory(Path.Combine(root, "names")).FullName);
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
        string packed = Path.Combine(dir, "Packed.sgdl");
        using (var zip = System.IO.Compression.ZipFile.Open(packed, System.IO.Compression.ZipArchiveMode.Create)) zip.CreateEntry("project.json");
        byte[] archive = File.ReadAllBytes(packed);
        Reject(() => ProjectFile.Open(packed), "a packed .sgdl of a later Studio is not opened");
        Check(File.ReadAllBytes(packed).SequenceEqual(archive), "a packed .sgdl is left as it was");
        File.Delete(packed);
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

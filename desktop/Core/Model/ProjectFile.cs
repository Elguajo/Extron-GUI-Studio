using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// The file changed after this window read it: another window or another program saved it.
public sealed class ProjectConflictException(string path, Document disk, string revision)
    : InvalidOperationException($"'{System.IO.Path.GetFileName(path)}' was changed outside this window. " +
        "This window's version is kept as a draft and can be saved as a copy.")
{
    public Document Disk { get; } = disk;
    public string Revision { get; } = revision;
}

// The last state of a window that ended without saving it. Stale: the project file changed since the draft's base.
public sealed record RecoveredDraft(Document Document, bool Stale, DateTime SavedAtUtc)
{
    internal string File { get; init; } = "";
}

// Why a project cannot have the name a person typed
public enum NameProblem { None, Empty, Characters, Taken }

// One window's project file, like PopkaStudio's save_project: a save names the revision it was made from and goes
// through a temporary file and a replace. The revision is the SHA-256 of the file, not a field in it, so moving Mute
// changes one line, and an edit outside the editor (Git, a text editor) is noticed too. Unlike PopkaStudio, a conflict
// or a failed write never drops this window's version: it stays in a draft next to the project.
public sealed class ProjectFile : IDisposable
{
    private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(2);
    private readonly string id = Guid.NewGuid().ToString("N")[..12];
    private readonly string draftDirectory;
    private FileStream owner;
    // A draft may be on its way to the disk on another thread (05-019). Whatever is done to the files holds the gate, and
    // a new save, draft or discard takes the next turn, so that an older write still waiting drops out.
    private readonly Lock gate = new();
    private int turn;
    private Task writing = Task.CompletedTask;
    private readonly List<RecoveredDraft> recovered;

    // A project's own extension (06-007). The text inside is the same as in .studio.json, which stays readable and writable.
    public static string Extension => ProjectSetup.Current.Extension;
    // What is opened and saved in place, and what a new project may be called, are two lists: earlier versions wrote
    // files this program makes no more of.
    private static readonly string[] Opened = [".jilo", ".sgdl", ".json"];
    public static bool IsProject(string path) => Opened.Any(ending => path.EndsWith(ending, StringComparison.OrdinalIgnoreCase));
    public static bool IsNewProject(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    public string Path { get; private set; }
    public string Revision { get; private set; }
    public Document Saved { get; private set; }
    // The file is a ZIP package (05-116). It opens and its drafts are kept, but this editor cannot write one yet, and JSON
    // never takes its place: its work is saved as a copy.
    public bool Packed { get; }
    public IReadOnlyList<RecoveredDraft> Recovered => recovered.AsReadOnly();

    private ProjectFile(string path, Document saved, string revision, string? draftFolder = null, bool packed = false)
    {
        draftDirectory = draftFolder ?? System.IO.Path.GetDirectoryName(path)!;
        Path = path;
        Saved = saved;
        Packed = packed;
        earlier = saved.Converted;
        Revision = revision;
        // Held while the window is open; the system removes it when the process ends, even in a crash.
        owner = new FileStream(Side(id, "owner"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        try { recovered = FindOrphans(); }
        catch { owner.Dispose(); throw; }
    }

    public static ProjectFile Create(string path, Document document)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = Encode(document);
        using (Lock(path)) Replace(path, bytes, overwrite: false);
        return new ProjectFile(path, document, Hash(bytes));
    }

    // Where a file of an earlier version is copied before the first save in this one: versions of the editor before it
    // cannot open the project any more. Each program names its own folder.
    public static string? EarlierFolder { get; set; }
    private bool earlier;

    // Without its folder the copy goes beside the project. Nowhere at all: the save fails and the file stays as it is.
    private void KeepEarlier(byte[] bytes)
    {
        if (EarlierFolder is not { } folder) return;
        try
        {
            Directory.CreateDirectory(folder);
            KeepIn(folder, bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { KeepIn(System.IO.Path.GetDirectoryName(Path)!, bytes); }
    }

    // Never over another copy: projects of one name may be saved within a second, also by two programs
    private void KeepIn(string folder, byte[] bytes)
    {
        string title = Title(Path), ending = System.IO.Path.GetFileName(Path)[title.Length..], name = $"{title} {DateTime.Now:yyyy-MM-dd HH-mm-ss}";
        for (int i = 1; ; i++)
        {
            string target = System.IO.Path.Combine(folder, (i == 1 ? name : $"{name} {i}") + ending);
            if (System.IO.File.Exists(target)) continue;
            try { Replace(target, bytes, overwrite: false); return; }
            catch (IOException) when (System.IO.File.Exists(target)) { }
        }
    }

    // Opening writes nothing to the project: no migration, no "modified" mark.
    public static ProjectFile Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = System.IO.File.ReadAllBytes(path);
        return new ProjectFile(path, Decode(path, bytes), Hash(bytes), packed: ProjectPackage.Is(bytes));
    }

    // What the file holds, for a look at it: no owner, no drafts, nothing beside the file (05-074)
    public static Document Peek(string path) => Decode(path, System.IO.File.ReadAllBytes(path));

    // The name a person knows the project by: the file's without its ending
    public static string Title(string path)
    {
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        return name.EndsWith(".studio", StringComparison.OrdinalIgnoreCase) ? name[..^7] : name;
    }

    // The same folder and ending under another name (05-074). The ending typed by hand is not written twice.
    public static string Beside(string path, string name)
    {
        string ending = System.IO.Path.GetFileName(path)[Title(path).Length..];
        name = name.Trim();
        if (name.EndsWith(ending, StringComparison.OrdinalIgnoreCase)) name = name[..^ending.Length].TrimEnd();
        return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, name + ending);
    }

    // What keeps the project, or a copy of it, from this name. Windows' rules everywhere: the file may travel there.
    public static NameProblem Problem(string path, string name, bool copy)
    {
        string target = Beside(path, name), title = Title(target);
        if (title.Length == 0) return NameProblem.Empty;
        if (name.Any(letter => letter < ' ' || "<>:\"/\\|?*".Contains(letter)) || Reserved.Contains(title.Split('.')[0].TrimEnd().ToUpperInvariant())) return NameProblem.Characters;
        bool same = string.Equals(target, path, StringComparison.OrdinalIgnoreCase);
        return (copy || !same) && Taken(target) ? NameProblem.Taken : NameProblem.None;
    }

    // "hall" and "Hall" are one name to Windows. Other systems keep both files, so there the folder is read (05-077).
    private static bool Taken(string target) => System.IO.File.Exists(target) || !OperatingSystem.IsWindows()
        && Directory.GetFiles(System.IO.Path.GetDirectoryName(target)!).Any(file => string.Equals(System.IO.Path.GetFileName(file), System.IO.Path.GetFileName(target), StringComparison.OrdinalIgnoreCase));

    private static readonly HashSet<string> Reserved =
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(i => new[] { $"COM{i}", $"LPT{i}" })];

    // The first of "Hall copy", "Hall copy 2"… that no file has
    public static string FreeName(string path, string name) => Enumerable.Range(1, int.MaxValue).Select(i => i == 1 ? name : $"{name} {i}")
        .First(one => !Taken(Beside(path, one)));

    // A copy byte for byte, or of the project as a window has it now. Never over a file.
    public static void Copy(string path, string target, Document? current = null) =>
        Replace(System.IO.Path.GetFullPath(target), current is null ? System.IO.File.ReadAllBytes(path) : Encode(current), overwrite: false);

    // A project no window of the editor holds
    public static void Rename(string path, string target) => Move(System.IO.Path.GetFullPath(path), System.IO.Path.GetFullPath(target), null);

    // The project this window holds, saved or not: only the name of its file changes
    public void Rename(string target)
    {
        target = System.IO.Path.GetFullPath(target);
        using var one = gate.EnterScope();
        // Held under both names on the way. "hall" for "Hall" is the same file to Windows, and is held already.
        string before = Path, holder = Side(target, id, "owner");
        var next = System.IO.File.Exists(holder) ? null : new FileStream(holder, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        try { Move(before, target, Side(id, "owner")); }
        catch { next?.Dispose(); throw; }
        Path = target;
        if (next is not null) { owner.Dispose(); owner = next; }
        for (int i = 0; i < recovered.Count; i++) recovered[i] = recovered[i] with { File = Beside(recovered[i].File, before, target) };
    }

    // The file and the drafts beside it, all of them or none
    private static void Move(string path, string target, string? mine)
    {
        string folder = System.IO.Path.GetDirectoryName(path)!, prefix = $".{System.IO.Path.GetFileName(path)}.";
        using var held = Lock(path);
        if (Directory.GetFiles(folder, prefix + "*.owner").Any(file => !string.Equals(file, mine, StringComparison.OrdinalIgnoreCase) && Alive(file)))
            throw new InvalidOperationException($"'{System.IO.Path.GetFileName(path)}' is open in another editor window. Close it there to rename it.");
        var moves = Directory.GetFiles(folder, prefix + "*.draft").Select(draft => (From: draft, To: Beside(draft, path, target))).Prepend((From: path, To: target)).ToList();
        int done = 0;
        try { for (; done < moves.Count; done++) Place(moves[done].From, moves[done].To); }
        catch
        {
            while (done-- > 0) Place(moves[done].To, moves[done].From);
            throw;
        }
    }

    // A draft's name once its project is called otherwise
    private static string Beside(string draft, string path, string target) => System.IO.Path.Combine(System.IO.Path.GetDirectoryName(draft)!,
        $".{System.IO.Path.GetFileName(target)}{System.IO.Path.GetFileName(draft)[(System.IO.Path.GetFileName(path).Length + 1)..]}");

    // Installed samples can live under Program Files. Only their drafts belong in the user profile.
    public static ProjectFile OpenSample(string path, string draftFolder)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = System.IO.File.ReadAllBytes(path);
        Directory.CreateDirectory(draftFolder);
        return new ProjectFile(path, Decode(path, bytes), Hash(bytes), draftFolder, ProjectPackage.Is(bytes));
    }

    public bool IsModified(Document current) => !current.SameAs(Saved);

    // The revision of the file as it is on disk now: differs from Revision after another window or program saved it.
    public string DiskRevision() => Hash(System.IO.File.ReadAllBytes(Path));

    public void Save(Document current)
    {
        Interlocked.Increment(ref turn);
        lock (gate) SaveNow(current);
    }

    // The same without waiting for the disk. A newer save, draft or discard makes this one void.
    public Task SaveLater(Document current) => Later(() => SaveNow(current));

    private Task Later(Action write)
    {
        int mine = Interlocked.Increment(ref turn);
        return writing = Task.Run(() => { lock (gate) if (mine == Volatile.Read(ref turn)) write(); });
    }

    private void SaveNow(Document current)
    {
        if (current.SameAs(Saved)) return;
        byte[] bytes = Encode(current);
        try
        {
            using (Lock(Path))
            {
                byte[] disk = System.IO.File.Exists(Path)
                    ? System.IO.File.ReadAllBytes(Path)
                    : throw new IOException($"'{System.IO.Path.GetFileName(Path)}' is gone.");
                string revision = Hash(disk);
                if (revision != Revision) throw new ProjectConflictException(Path, Decode(Path, disk), revision);
                if (Packed) throw new IOException($"'{System.IO.Path.GetFileName(Path)}' is a packed project. This version of the editor opens it but cannot save it in place yet. Save a copy.");
                if (earlier) KeepEarlier(disk);
                Replace(Path, bytes, overwrite: true);
            }
        }
        catch
        {
            WriteDraft(current, stale: false);
            throw;
        }
        Saved = current;
        earlier = false;
        Revision = Hash(bytes);
        DropDraft();
    }

    // The local version after a conflict: a new file, never over an existing one.
    public ProjectFile SaveCopy(Document current, string path)
    {
        var copy = Create(path, current);
        DiscardDraft();
        return copy;
    }

    public void KeepDraft(Document current, bool stale = false)
    {
        Interlocked.Increment(ref turn);
        lock (gate) WriteDraft(current, stale);
    }

    public Task KeepDraftLater(Document current, bool stale = false) => Later(() => WriteDraft(current, stale));

    private void WriteDraft(Document current, bool stale)
    {
        // A second crash must not rebase a recovered, stale draft onto the newer file.
        var draft = new JsonObject { ["base"] = stale ? "" : Revision, ["project"] = current.Envelope() };
        Replace(Side(id, "draft"), ProjectText.Format(draft), overwrite: true);
    }

    public void DiscardDraft()
    {
        Interlocked.Increment(ref turn);
        lock (gate) DropDraft();
    }

    private void DropDraft() => System.IO.File.Delete(Side(id, "draft"));

    public void DiscardRecovered(RecoveredDraft draft)
    {
        if (!recovered.Contains(draft)) return;
        System.IO.File.Delete(draft.File);
        recovered.Remove(draft);
    }

    public void DiscardRecovered()
    {
        foreach (var draft in recovered) System.IO.File.Delete(draft.File);
        recovered.Clear();
    }

    public void Dispose()
    {
        // A draft under way belongs to unsaved work: it lands before the file is let go. Its failure was the window's to tell.
        try { writing.Wait(); }
        catch (AggregateException) { }
        owner.Dispose();
    }

    // The file itself goes too: the safety copy of a project that never got a file of its own (05-054)
    public void Delete()
    {
        Dispose();
        DiscardDraft();
        System.IO.File.Delete(Path);
    }

    // The projects of a folder that no window holds: what an ended editor left behind
    // Earlier versions named theirs *.studio.json: found too, so that an update loses no unsaved work.
    public static IReadOnlyList<string> Abandoned(string folder) => !Directory.Exists(folder) ? [] :
        [.. Directory.GetFiles(folder, "*" + Extension).Concat(Directory.GetFiles(folder, "*.studio.json")).Where(file => System.IO.Path.GetFileName(file) is var name && name[0] != '.' &&
            !Directory.GetFiles(folder, $".{name}.*.owner").Any(Alive)).Order(StringComparer.OrdinalIgnoreCase)];

    private string Side(string window, string kind) => Side(Path, window, kind);
    private string Side(string path, string window, string kind) =>
        System.IO.Path.Combine(draftDirectory, $".{System.IO.Path.GetFileName(path)}.{window}.{kind}");

    // Drafts of windows whose owner file is gone or no longer held: they ended without saving.
    private List<RecoveredDraft> FindOrphans()
    {
        string prefix = $".{System.IO.Path.GetFileName(Path)}.";
        // A killed process releases its owner file, but the file may stay (checked 18.12.2026 with Stop-Process).
        foreach (string file in Directory.GetFiles(draftDirectory, prefix + "*.owner"))
            if (file != Side(id, "owner") && !Alive(file)) System.IO.File.Delete(file);
        var found = new List<RecoveredDraft>();
        foreach (string file in Directory.GetFiles(draftDirectory, prefix + "*.draft"))
        {
            string window = System.IO.Path.GetFileName(file)[prefix.Length..^".draft".Length];
            if (window == id || Alive(Side(window, "owner"))) continue;
            try
            {
                if (JsonNode.Parse(System.IO.File.ReadAllText(file)) is not JsonObject draft || draft["project"] is null) continue;
                var document = Document.Read(draft["project"]!.ToJsonString());
                found.Add(new(document, draft["base"]?.GetValue<string>() != Revision, System.IO.File.GetLastWriteTimeUtc(file)) { File = file });
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException or InvalidOperationException or IOException)
            {
                // A draft that cannot be read cannot be offered; it stays on disk for a person to look at.
            }
        }
        return found.OrderByDescending(draft => draft.SavedAtUtc).ToList();
    }

    private static bool Alive(string ownerFile)
    {
        try
        {
            using var probe = new FileStream(ownerFile, FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (FileNotFoundException) { return false; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
    }

    // Editor windows are separate processes, so the check and the replace hold a lock file rather than a thread lock.
    // Public with Replace and Hash: a format of another maker is kept with the same care.
    public static FileStream Lock(string path)
    {
        string file = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, $".{System.IO.Path.GetFileName(path)}.lock");
        var until = DateTime.UtcNow + LockWait;
        while (true)
        {
            try { return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
            catch (Exception ex) when ((ex is IOException or UnauthorizedAccessException) && DateTime.UtcNow < until)
            {
                Thread.Sleep(25);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException)
            {
                throw new IOException($"'{System.IO.Path.GetFileName(path)}' is busy: {ex.Message}", ex);
            }
        }
    }

    // Like PopkaStudio's write_project: a temporary file in the same folder, then os.replace. A failure leaves the
    // old file as it was and removes the temporary one. The check gets the closed temporary file before it takes the place.
    public static void Replace(string target, byte[] bytes, bool overwrite, Action<string>? check = null)
    {
        string temp = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(target)!,
            $".{System.IO.Path.GetFileName(target)}.{Guid.NewGuid():N}.tmp");
        try
        {
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            check?.Invoke(temp);
            if (overwrite) System.IO.File.Move(temp, target, overwrite: true);
            else Place(temp, target);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException($"Cannot write '{System.IO.Path.GetFileName(target)}': {ex.Message}", ex);
        }
        finally
        {
            System.IO.File.Delete(temp);
        }
    }

    // Moves a file to a name nobody has. Windows refuses a taken name in the same step. Elsewhere .NET looks first and then
    // renames over whatever is there, so of two files that came at once one was lost (05-132): the name is taken first.
    private static void Place(string from, string target)
    {
        // Another case of the same name can be the same file, which has the name already
        if (OperatingSystem.IsWindows() || string.Equals(from, target, StringComparison.OrdinalIgnoreCase))
        {
            System.IO.File.Move(from, target);
            return;
        }
        new FileStream(target, FileMode.CreateNew, FileAccess.Write).Dispose();
        try { System.IO.File.Move(from, target, overwrite: true); }
        catch
        {
            System.IO.File.Delete(target);
            throw;
        }
    }

    public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static byte[] Encode(Document document) => ProjectText.Format(document.Envelope());

    // JSON or a ZIP package is told by the content: both are in use under one ending. The container of .jilo is not chosen
    // yet, so a packed one is a later editor's: told from a damaged file and left alone.
    private const string PackedEnding = ".sgdl";

    private static Document Decode(string path, byte[] bytes)
    {
        if (!ProjectPackage.Is(bytes)) return Document.Read(Encoding.UTF8.GetString(bytes).TrimStart('﻿'));
        if (!path.EndsWith(PackedEnding, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("This project was saved by a newer version of the editor. Update the editor to open it.");
        try { return Document.ReadPackage(ProjectPackage.Read(bytes)); }
        catch (ProjectPackageException ex) { throw new InvalidDataException($"This project file cannot be opened: {ex.Message}. The file was not changed.", ex); }
    }
}

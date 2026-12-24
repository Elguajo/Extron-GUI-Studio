using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

// The file changed after this window read it: another window or another program saved it.
public sealed class ProjectConflictException(string path, StudioDocument disk, string revision)
    : InvalidOperationException($"'{System.IO.Path.GetFileName(path)}' was changed outside this window. " +
        "This window's version is kept as a draft and can be saved as a copy.")
{
    public StudioDocument Disk { get; } = disk;
    public string Revision { get; } = revision;
}

// The last state of a window that ended without saving it. Stale: the project file changed since the draft's base.
public sealed record RecoveredDraft(StudioDocument Document, bool Stale, DateTime SavedAtUtc)
{
    internal string File { get; init; } = "";
}

// One window's project file, like PopkaStudio's save_project: a save names the revision it was made from and goes
// through a temporary file and a replace. The revision is the SHA-256 of the file, not a field in it, so moving Mute
// changes one line, and an edit outside Studio (Git, a text editor) is noticed too. Unlike PopkaStudio, a conflict
// or a failed write never drops this window's version: it stays in a draft next to the project.
public sealed class ProjectFile : IDisposable
{
    private static readonly TimeSpan LockWait = TimeSpan.FromSeconds(2);
    private static readonly JsonSerializerOptions Text = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    private readonly string id = Guid.NewGuid().ToString("N")[..12];
    private readonly string draftDirectory;
    private readonly FileStream owner;
    private readonly List<RecoveredDraft> recovered;

    // A project's own extension (06-007). The text inside is the same as in .studio.json, which stays readable and writable.
    public const string Extension = ".sgdl";
    public static bool IsProject(string path) =>
        path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) || path.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

    public string Path { get; }
    public string Revision { get; private set; }
    public StudioDocument Saved { get; private set; }
    public IReadOnlyList<RecoveredDraft> Recovered => recovered.AsReadOnly();

    private ProjectFile(string path, StudioDocument saved, string revision, string? draftFolder = null)
    {
        draftDirectory = draftFolder ?? System.IO.Path.GetDirectoryName(path)!;
        Path = path;
        Saved = saved;
        Revision = revision;
        // Held while the window is open; the system removes it when the process ends, even in a crash.
        owner = new FileStream(Side(id, "owner"), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        try { recovered = FindOrphans(); }
        catch { owner.Dispose(); throw; }
    }

    public static ProjectFile Create(string path, StudioDocument document)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = Encode(document);
        using (Lock(path)) Replace(path, bytes, overwrite: false);
        return new ProjectFile(path, document, Hash(bytes));
    }

    // Opening writes nothing to the project: no migration, no "modified" mark.
    public static ProjectFile Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = System.IO.File.ReadAllBytes(path);
        return new ProjectFile(path, Decode(bytes), Hash(bytes));
    }

    // Installed samples can live under Program Files. Only their drafts belong in the user profile.
    public static ProjectFile OpenSample(string path, string draftFolder)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = System.IO.File.ReadAllBytes(path);
        Directory.CreateDirectory(draftFolder);
        return new ProjectFile(path, Decode(bytes), Hash(bytes), draftFolder);
    }

    public bool IsModified(StudioDocument current) => !current.SameAs(Saved);

    // The revision of the file as it is on disk now: differs from Revision after another window or program saved it.
    public string DiskRevision() => Hash(System.IO.File.ReadAllBytes(Path));

    public void Save(StudioDocument current)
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
                if (revision != Revision) throw new ProjectConflictException(Path, Decode(disk), revision);
                Replace(Path, bytes, overwrite: true);
            }
        }
        catch
        {
            KeepDraft(current);
            throw;
        }
        Saved = current;
        Revision = Hash(bytes);
        DiscardDraft();
    }

    // The local version after a conflict: a new file, never over an existing one.
    public ProjectFile SaveCopy(StudioDocument current, string path)
    {
        var copy = Create(path, current);
        DiscardDraft();
        return copy;
    }

    public void KeepDraft(StudioDocument current, bool stale = false)
    {
        // A second crash must not rebase a recovered, stale draft onto the newer file.
        var draft = new JsonObject { ["base"] = stale ? "" : Revision, ["project"] = JsonNode.Parse(current.Serialize()) };
        Replace(Side(id, "draft"), Encoding.UTF8.GetBytes(Format(draft)), overwrite: true);
    }

    public void DiscardDraft() => System.IO.File.Delete(Side(id, "draft"));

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

    public void Dispose() => owner.Dispose();

    // The file itself goes too: the safety copy of a project that never got a file of its own (05-054)
    public void Delete()
    {
        Dispose();
        DiscardDraft();
        System.IO.File.Delete(Path);
    }

    // The projects of a folder that no window holds: what an ended Studio left behind
    public static IReadOnlyList<string> Abandoned(string folder) => !Directory.Exists(folder) ? [] :
        [.. Directory.GetFiles(folder, "*.studio.json").Where(file => System.IO.Path.GetFileName(file) is var name && name[0] != '.' &&
            !Directory.GetFiles(folder, $".{name}.*.owner").Any(Alive)).Order(StringComparer.OrdinalIgnoreCase)];

    private string Side(string window, string kind) =>
        System.IO.Path.Combine(draftDirectory, $".{System.IO.Path.GetFileName(Path)}.{window}.{kind}");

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
                var document = StudioDocument.Read(draft["project"]!.ToJsonString());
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

    // Studio windows are separate processes, so the check and the replace hold a lock file rather than a thread lock.
    internal static FileStream Lock(string path)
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
    internal static void Replace(string target, byte[] bytes, bool overwrite, Action<string>? check = null)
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
            System.IO.File.Move(temp, target, overwrite);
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

    internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static byte[] Encode(StudioDocument document) =>
        Encoding.UTF8.GetBytes(Format(JsonNode.Parse(document.Serialize())!));

    // The next .sgdl is planned as a ZIP (docs/format/SGDL_SPEC.ru.md). This Studio tells it from a damaged file and leaves it alone.
    private static StudioDocument Decode(byte[] bytes) => bytes.AsSpan().StartsWith("PK"u8)
        ? throw new InvalidDataException("This project was saved by a newer Studio. Update Studio to open it.")
        : StudioDocument.Read(Encoding.UTF8.GetString(bytes).TrimStart('﻿'));

    // Stable text for Git: two-space indent, LF, an array of numbers or strings on one line. Moving Mute changes
    // only its "rect" line.
    internal static string Format(JsonNode node)
    {
        var text = new StringBuilder();
        Write(text, node, 0);
        return text.Append('\n').ToString();
    }

    private static void Write(StringBuilder text, JsonNode? node, int depth)
    {
        string indent = new(' ', 2 * depth + 2);
        switch (node)
        {
            case JsonObject { Count: > 0 } obj:
                text.Append("{\n");
                int field = 0;
                foreach (var (name, value) in obj)
                {
                    text.Append(indent).Append(JsonSerializer.Serialize(name, Text)).Append(": ");
                    Write(text, value, depth + 1);
                    text.Append(++field < obj.Count ? ",\n" : "\n");
                }
                text.Append(' ', 2 * depth).Append('}');
                break;
            case JsonArray array when array.Any(item => item is JsonObject { Count: > 0 } or JsonArray { Count: > 0 }):
                text.Append("[\n");
                for (int i = 0; i < array.Count; i++)
                {
                    text.Append(indent);
                    Write(text, array[i], depth + 1);
                    text.Append(i + 1 < array.Count ? ",\n" : "\n");
                }
                text.Append(' ', 2 * depth).Append(']');
                break;
            case JsonArray array:
                text.Append('[').AppendJoin(", ", array.Select(item => item?.ToJsonString(Text) ?? "null")).Append(']');
                break;
            default:
                text.Append(node?.ToJsonString(Text) ?? "null");
                break;
        }
    }
}

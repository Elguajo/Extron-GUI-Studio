using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl;

/// <summary>
/// A GDL file at the serialization level: the KP container and the NRBF graph of ProjectGCP.
/// Other entries (the .tgz4 build) are kept unchanged unless <see cref="DropBuild"/> is called.
/// </summary>
public sealed class GdlFile
{
    public const string SupportedLibrary = "GUI Designer, Version=1.28.0.7,";

    public required KpArchive Archive { get; init; }
    public required NrbfDocument Project { get; init; }

    public static GdlFile Open(string path, GdlLimits? limits = null)
    {
        limits ??= GdlLimits.Default;
        return Load(KpArchive.Read(path, limits), limits);
    }

    public static GdlFile Load(byte[] fileBytes, GdlLimits? limits = null)
    {
        limits ??= GdlLimits.Default;
        return Load(KpArchive.Read(fileBytes, limits), limits);
    }

    static GdlFile Load(KpArchive archive, GdlLimits limits)
    {
        var doc = NrbfReader.Read(archive.ProjectEntry.ReadData(limits), limits);
        var root = doc.Root;
        if (root.TypeName != "Extron.GUICPro.PBProject")
            throw new GdlFormatException($"root is {root.TypeName}, expected Extron.GUICPro.PBProject");
        var lib = root.Metadata.LibraryId is { } id && doc.Libraries.TryGetValue(id, out var l) ? l.Name : "";
        if (!lib.StartsWith(SupportedLibrary, StringComparison.Ordinal))
            throw new GdlFormatException($"unsupported GUI Designer version: {lib}");
        return new GdlFile { Archive = archive, Project = doc };
    }

    /// <summary>Removes the .tgz4 build entry, which no longer matches an edited project.</summary>
    public void DropBuild() => Archive.Entries.RemoveAll(e => e.Name != KpArchive.ProjectEntryName);

    /// <summary>Serializes the graph. ProjectGCP is recompressed only if its bytes changed.</summary>
    public byte[] ToBytes()
    {
        var payload = NrbfWriter.Write(Project);
        var old = Archive.ProjectEntry;
        if (old.UncompressedSize != payload.Length || old.Crc != Crc32.Compute(payload))
            Archive.Entries[0] = KpEntry.Create(KpArchive.ProjectEntryName, payload);
        return Archive.ToBytes();
    }

    /// <summary>
    /// Writes to a temporary file next to <paramref name="path"/>, reads it back and checks the payload,
    /// then moves it into place. An existing file is replaced only when <paramref name="overwrite"/> is true.
    /// </summary>
    public void Save(string path, bool overwrite = false)
    {
        var full = Path.GetFullPath(path);
        if (File.Exists(full) && !overwrite) throw new IOException($"{full} already exists");
        var bytes = ToBytes();
        var temp = full + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
        try
        {
            File.WriteAllBytes(temp, bytes);
            var check = Open(temp);
            if (!NrbfWriter.Write(check.Project).AsSpan().SequenceEqual(NrbfWriter.Write(Project)))
                throw new GdlFormatException("verification of the written file failed");
            File.Move(temp, full, overwrite);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
        }
    }
}

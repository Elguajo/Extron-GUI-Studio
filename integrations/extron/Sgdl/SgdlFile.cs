using Editor.Core.Model;

namespace Extron.Studio.Sgdl;

// The .sgdl file changed after it was read. The project that could not be saved stays with the caller and can go to a copy.
public sealed class SgdlConflictException(string path, string revision)
    : InvalidOperationException($"'{System.IO.Path.GetFileName(path)}' was changed outside this window. Save this version as a copy.")
{
    public string Revision { get; } = revision;
}

// A .sgdl project on disk (06-008, section 10 of docs/format/SGDL_SPEC.ru.md), with the rules and the code of ProjectFile:
// a revision is the hash of the file, a save goes through a checked temporary file and a replace. Drafts and windows
// stay with ProjectFile, which reads the editor's own jilo/5 from the same container (05-116).
public sealed class SgdlFile
{
    // More than any project within the limits of the specification, so a wrong file is refused before it fills the memory
    public const long LargestFile = 256L * 1024 * 1024;

    public string Path { get; }
    public string Revision { get; private set; }
    public SgdlProject Saved { get; private set; }

    private SgdlFile(string path, SgdlProject saved, string revision) => (Path, Saved, Revision) = (path, saved, revision);

    // Opening writes nothing
    public static SgdlFile Open(string path)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = Load(path);
        return new SgdlFile(path, SgdlProject.Read(bytes), ProjectFile.Hash(bytes));
    }

    // A new file or a copy, never over an existing one
    public static SgdlFile Create(string path, SgdlProject project)
    {
        path = System.IO.Path.GetFullPath(path);
        byte[] bytes = project.Write();
        using (ProjectFile.Lock(path)) Put(path, bytes, overwrite: false);
        return new SgdlFile(path, project, ProjectFile.Hash(bytes));
    }

    public bool IsModified(SgdlProject current) => !current.SameAs(Saved);

    // After a refusal or a failed write the file is as it was and the project is still modified
    public void Save(SgdlProject current)
    {
        if (!IsModified(current)) return;
        byte[] bytes = current.Write();
        using (ProjectFile.Lock(Path))
        {
            if (!File.Exists(Path)) throw new IOException($"'{System.IO.Path.GetFileName(Path)}' is gone.");
            string disk = ProjectFile.Hash(Load(Path));
            if (disk != Revision) throw new SgdlConflictException(Path, disk);
            Put(Path, bytes, overwrite: true);
        }
        Saved = current;
        Revision = ProjectFile.Hash(bytes);
    }

    // SgdlProject.Write has read the bytes back as a project; here the disk must hold the same bytes
    private static void Put(string path, byte[] bytes, bool overwrite) => ProjectFile.Replace(path, bytes, overwrite, temp =>
    {
        if (!File.ReadAllBytes(temp).AsSpan().SequenceEqual(bytes)) throw new IOException($"'{System.IO.Path.GetFileName(path)}' was not written correctly.");
    });

    private static byte[] Load(string path) => new FileInfo(path).Length <= LargestFile ? File.ReadAllBytes(path)
        : throw new SgdlException(SgdlError.Package, $"This .sgdl file cannot be opened: it is larger than {LargestFile} bytes.");
}

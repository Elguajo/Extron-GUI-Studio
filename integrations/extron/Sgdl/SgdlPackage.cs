using Editor.Core.Model;
using System.IO.Compression;
using System.Text.Json.Nodes;

namespace Extron.Studio.Sgdl;

// Section 10 of docs/format/SGDL_SPEC.ru.md: what kind of trouble a file is in
public enum SgdlError { Package, Version, Identity, Reference, Resource, Parameter, Target }

public sealed class SgdlException(SgdlError error, string message, Exception? inner = null) : FormatException(message, inner)
{
    public SgdlError Error { get; } = error;
}

// The .sgdl container (06-008): a ZIP with one project.json, approved by the owner on 24.12.2026. The core reads it; what
// is in the project.json of this draft, and how it is written, is known here.
public static class SgdlPackage
{
    public const string ProjectEntry = ProjectPackage.ProjectEntry;
    public const int LargestProject = ProjectPackage.LargestProject;

    private static readonly DateTimeOffset NoTime = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static bool Is(ReadOnlySpan<byte> file) => ProjectPackage.Is(file);

    public static JsonObject Read(byte[] file)
    {
        try { return ProjectPackage.Read(file); }
        catch (ProjectPackageException ex) { throw Broken(ex.Message, ex, ex.Pictures ? SgdlError.Resource : SgdlError.Package); }
    }

    // The same project gives the same bytes: a file's revision is the hash of its content
    public static byte[] Write(JsonObject project)
    {
        byte[] text = ProjectFormat.Write(project);
        if (text.Length > LargestProject) throw Broken($"{ProjectEntry} is larger than {LargestProject} bytes");
        using var file = new MemoryStream();
        using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = zip.CreateEntry(ProjectEntry);
            entry.LastWriteTime = NoTime;
            using var stream = entry.Open();
            stream.Write(text);
        }
        return file.ToArray();
    }

    private static SgdlException Broken(string why, Exception? inner = null, SgdlError error = SgdlError.Package) =>
        new(error, $"This .sgdl file cannot be opened: {why}.", inner);
}

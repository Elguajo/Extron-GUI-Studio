using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Editor.Core.Model;

// Why a package cannot be read. Pictures: the package may be sound, but this editor does not read pictures from it yet.
public sealed class ProjectPackageException(string why, bool pictures = false, Exception? inner = null) : FormatException(why, inner)
{
    public bool Pictures { get; } = pictures;
}

// A project packed as a ZIP with one project.json (06-008, 05-116). Entries are read by name and never unpacked to a
// folder. Pictures in assets/ come next: until then a file with them is refused, not cut. What the project.json means is
// not known here: the editor and a format of another maker read it each in its own way.
public static partial class ProjectPackage
{
    public const string ProjectEntry = "project.json";
    // Trial limits, to be compared with large projects
    public const int MostEntries = 4096;
    public const int LargestProject = 16 * 1024 * 1024;
    public const int Deepest = 64;

    [GeneratedRegex("^assets/[a-z0-9-]{1,64}\\.png\\z")]
    private static partial Regex AssetPattern();

    public static bool Is(ReadOnlySpan<byte> file) => file.StartsWith("PK"u8);

    public static JsonObject Read(byte[] file)
    {
        if (!Is(file)) throw new ProjectPackageException("this is not a ZIP file");
        try
        {
            using var zip = new ZipArchive(new MemoryStream(file, writable: false), ZipArchiveMode.Read);
            if (zip.Entries.Count > MostEntries) throw new ProjectPackageException($"more than {MostEntries} entries");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName != ProjectEntry && !AssetPattern().IsMatch(entry.FullName)) throw new ProjectPackageException($"unexpected entry '{entry.FullName}'");
                if (!names.Add(entry.FullName)) throw new ProjectPackageException($"'{entry.FullName}' is there twice");
                if (entry.IsEncrypted) throw new ProjectPackageException($"'{entry.FullName}' is encrypted");
                if ((entry.ExternalAttributes >> 16 & 0xF000) == 0xA000) throw new ProjectPackageException($"'{entry.FullName}' is a link to another file");
            }
            if (!names.Contains(ProjectEntry)) throw new ProjectPackageException($"{ProjectEntry} is missing");
            if (names.Count > 1) throw new ProjectPackageException($"pictures inside a project cannot be read yet: {names.First(name => name != ProjectEntry)}", pictures: true);
            return Parse(Content(zip.GetEntry(ProjectEntry)!));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException) { throw new ProjectPackageException("the ZIP is damaged", inner: ex); }
    }

    // The size a file declares may lie, so what really comes out is counted
    private static byte[] Content(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var content = new MemoryStream();
        var part = new byte[81920];
        for (int read; (read = stream.Read(part)) > 0;)
        {
            if (content.Length + read > LargestProject) throw new ProjectPackageException($"{entry.FullName} is larger than {LargestProject} bytes");
            content.Write(part, 0, read);
        }
        byte[] bytes = content.ToArray();
        return Crc(bytes) == entry.Crc32 ? bytes : throw new ProjectPackageException($"{entry.FullName} is damaged");
    }

    private static JsonObject Parse(byte[] text)
    {
        if (text.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) throw new ProjectPackageException($"{ProjectEntry} starts with a byte order mark");
        try
        {
            return JsonNode.Parse(new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(text),
                documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = Deepest }) as JsonObject
                ?? throw new ProjectPackageException($"{ProjectEntry} is not a JSON object");
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException) { throw new ProjectPackageException($"{ProjectEntry} is not correct JSON: {ex.Message.TrimEnd('.')}", inner: ex); }
    }

    // ZipArchive does not compare it
    private static uint Crc(byte[] bytes)
    {
        uint crc = uint.MaxValue;
        foreach (byte one in bytes)
        {
            crc ^= one;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) == 0 ? crc >> 1 : crc >> 1 ^ 0xEDB88320;
        }
        return ~crc;
    }
}

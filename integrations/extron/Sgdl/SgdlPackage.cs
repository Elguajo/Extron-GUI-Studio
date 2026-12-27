using Editor.Core.Model;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Extron.Studio.Sgdl;

// Section 10 of docs/format/SGDL_SPEC.ru.md: what kind of trouble a file is in
public enum SgdlError { Package, Version, Identity, Reference, Resource, Parameter, Target }

public sealed class SgdlException(SgdlError error, string message, Exception? inner = null) : FormatException(message, inner)
{
    public SgdlError Error { get; } = error;
}

// The .sgdl container (06-008): a ZIP with one project.json, approved by the owner on 24.12.2026. Entries are read by
// name and never unpacked to a folder. Pictures in assets/ come next: until then a file with them is refused, not cut.
public static partial class SgdlPackage
{
    public const string ProjectEntry = "project.json";
    // Trial limits of the specification, to be compared with large projects
    public const int MostEntries = 4096;
    public const int LargestProject = 16 * 1024 * 1024;
    public const int Deepest = 64;

    private static readonly DateTimeOffset NoTime = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [GeneratedRegex("^assets/[a-z0-9-]{1,64}\\.png\\z")]
    private static partial Regex AssetPattern();

    public static bool Is(ReadOnlySpan<byte> file) => file.StartsWith("PK"u8);

    public static JsonObject Read(byte[] file)
    {
        if (!Is(file)) throw Broken("this is not a ZIP file");
        try
        {
            using var zip = new ZipArchive(new MemoryStream(file, writable: false), ZipArchiveMode.Read);
            if (zip.Entries.Count > MostEntries) throw Broken($"more than {MostEntries} entries");
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in zip.Entries)
            {
                if (entry.FullName != ProjectEntry && !AssetPattern().IsMatch(entry.FullName)) throw Broken($"unexpected entry '{entry.FullName}'");
                if (!names.Add(entry.FullName)) throw Broken($"'{entry.FullName}' is there twice");
                if (entry.IsEncrypted) throw Broken($"'{entry.FullName}' is encrypted");
                if ((entry.ExternalAttributes >> 16 & 0xF000) == 0xA000) throw Broken($"'{entry.FullName}' is a link to another file");
            }
            if (!names.Contains(ProjectEntry)) throw Broken($"{ProjectEntry} is missing");
            if (names.Count > 1) throw new SgdlException(SgdlError.Resource, $"This Studio cannot read pictures inside .sgdl yet: {names.First(name => name != ProjectEntry)}.");
            return Parse(Content(zip.GetEntry(ProjectEntry)!));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or NotSupportedException) { throw Broken("the ZIP is damaged", ex); }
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

    // The size a file declares may lie, so what really comes out is counted
    private static byte[] Content(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        using var content = new MemoryStream();
        var part = new byte[81920];
        for (int read; (read = stream.Read(part)) > 0;)
        {
            if (content.Length + read > LargestProject) throw Broken($"{entry.FullName} is larger than {LargestProject} bytes");
            content.Write(part, 0, read);
        }
        byte[] bytes = content.ToArray();
        return Crc(bytes) == entry.Crc32 ? bytes : throw Broken($"{entry.FullName} is damaged");
    }

    private static JsonObject Parse(byte[] text)
    {
        if (text.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) throw Broken($"{ProjectEntry} starts with a byte order mark");
        try
        {
            return JsonNode.Parse(new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(text),
                documentOptions: new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = Deepest }) as JsonObject
                ?? throw Broken($"{ProjectEntry} is not a JSON object");
        }
        catch (Exception ex) when (ex is JsonException or DecoderFallbackException) { throw Broken($"{ProjectEntry} is not correct JSON: {ex.Message.TrimEnd('.')}", ex); }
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

    private static SgdlException Broken(string why, Exception? inner = null) => new(SgdlError.Package, $"This .sgdl file cannot be opened: {why}.", inner);
}

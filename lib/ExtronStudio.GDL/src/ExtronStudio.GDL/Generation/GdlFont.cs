using System.Buffers.Binary;
using System.Text;

namespace ExtronStudio.Gdl.Generation;

/// <summary>
/// A TrueType font to embed in a project (RESOURCE_SYSTEM.ru.md, E-025). Embed only fonts whose licence allows it,
/// such as OFL-1.1; the caller is responsible for the licence and for recording where the file came from.
/// As a guard the font must declare a free licence in its name table (name id 13 or 14: SIL Open Font License,
/// Apache License or Ubuntu Font Licence), and fonts that name Microsoft or Extron are refused. Arial, for one,
/// names only Monotype in its copyright but "Microsoft supplied font" in its licence, so the licence is what counts.
/// GUI Designer names the resource "&lt;family&gt; Regular Bold Italic" and copies the file into the .tgz4 unchanged.
/// </summary>
public sealed class GdlFont
{
    static readonly string[] Refused = ["Microsoft", "Extron"];
    static readonly string[] FreeLicences = ["Open Font License", "scripts.sil.org/OFL", "openfontlicense.org", "Apache License", "apache.org/licenses", "Ubuntu Font Licence"];

    public string Family { get; }
    public byte[] Data { get; }
    public string FileName { get; }

    /// <summary>Copyright notice from the font's name table (name id 0), for the record of origin.</summary>
    public string? Copyright { get; }

    /// <summary>Licence description from the name table (name id 13).</summary>
    public string? License { get; }

    /// <summary>Licence URL from the name table (name id 14).</summary>
    public string? LicenseUrl { get; }

    public GdlFont(string family, byte[] data, string fileName)
    {
        if (string.IsNullOrWhiteSpace(family)) throw new ArgumentException("font family is empty", nameof(family));
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("font file name is empty", nameof(fileName));
        if (data.Length < 12 || BinaryPrimitives.ReadUInt32BigEndian(data) != 0x00010000)
            throw new ArgumentException("font must be a TrueType file (sfnt version 1.0)", nameof(data));
        var names = Names(data);
        foreach (var id in new[] { 0, 7, 8, 13, 14 })
            if (names.TryGetValue(id, out var text) && Refused.FirstOrDefault(r => text.Contains(r, StringComparison.OrdinalIgnoreCase)) is { } owner)
                throw new ArgumentException($"{owner} fonts are not embedded; use a free font such as Liberation Sans or Lato (OFL)", nameof(data));
        var licence = string.Join(" ", new[] { 13, 14 }.Select(id => names.GetValueOrDefault(id) ?? ""));
        if (!FreeLicences.Any(l => licence.Contains(l, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("the font declares no free licence (name id 13/14: OFL, Apache or Ubuntu Font Licence); embed only free fonts", nameof(data));
        Family = family;
        Data = data;
        FileName = Path.GetFileName(fileName);
        Copyright = names.GetValueOrDefault(0);
        License = names.GetValueOrDefault(13);
        LicenseUrl = names.GetValueOrDefault(14);
    }

    public static GdlFont Load(string family, string path) => new(family, File.ReadAllBytes(path), path);

    /// <summary>Resource and reference name GUI Designer uses for the family (E-011).</summary>
    public string ResourceName => GdlResources.FontResourceName(Family);

    /// <summary>Name records 0 (copyright), 7 (trademark), 8 (manufacturer), 13 (licence), 14 (licence URL): Windows Unicode or Mac Roman.</summary>
    static Dictionary<int, string> Names(byte[] font)
    {
        var result = new Dictionary<int, string>();
        try
        {
            int tables = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(4));
            for (int i = 0; i < tables; i++)
            {
                int entry = 12 + i * 16;
                if (Encoding.ASCII.GetString(font, entry, 4) != "name") continue;
                int start = checked((int)BinaryPrimitives.ReadUInt32BigEndian(font.AsSpan(entry + 8)));
                int count = BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(start + 2));
                int strings = start + BinaryPrimitives.ReadUInt16BigEndian(font.AsSpan(start + 4));
                for (int r = 0; r < count; r++)
                {
                    var rec = font.AsSpan(start + 6 + r * 12, 12);
                    int platform = BinaryPrimitives.ReadUInt16BigEndian(rec), nameId = BinaryPrimitives.ReadUInt16BigEndian(rec[6..]);
                    int length = BinaryPrimitives.ReadUInt16BigEndian(rec[8..]), offset = BinaryPrimitives.ReadUInt16BigEndian(rec[10..]);
                    if (nameId is not (0 or 7 or 8 or 13 or 14) || platform is not (1 or 3)) continue;
                    var bytes = font.AsSpan(strings + offset, length);
                    var text = platform == 3 ? Encoding.BigEndianUnicode.GetString(bytes) : Encoding.Latin1.GetString(bytes);
                    if (platform == 3 || !result.ContainsKey(nameId)) result[nameId] = text;
                }
            }
        }
        catch (Exception e) when (e is ArgumentOutOfRangeException or OverflowException)
        {
            throw new ArgumentException("font name table is damaged", nameof(font), e);
        }
        return result;
    }
}

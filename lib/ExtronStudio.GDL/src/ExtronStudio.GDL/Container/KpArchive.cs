using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using ExtronStudio.Gdl.Diagnostics;

namespace ExtronStudio.Gdl.Container;

/// <summary>
/// One entry of a KP container: a ZIP-like record with the signatures "KP" instead of "PK".
/// Header fields are kept as read so an unchanged entry is written back byte for byte.
/// </summary>
public sealed class KpEntry
{
    public required string Name { get; init; }
    public ushort VersionMadeBy { get; init; } = 20;
    public ushort VersionNeeded { get; init; } = 20;
    public ushort Flags { get; init; }
    public ushort Method { get; init; } = 8;
    public ushort DosTime { get; init; }
    public ushort DosDate { get; init; } = KpArchive.GuiDesignerDosDate;
    public uint Crc { get; init; }
    public uint UncompressedSize { get; init; }
    public required byte[] CompressedData { get; init; }
    public byte[] LocalExtra { get; init; } = [];
    public byte[] CentralExtra { get; init; } = [];
    public byte[] Comment { get; init; } = [];
    public ushort InternalAttributes { get; init; }
    public uint ExternalAttributes { get; init; }

    /// <summary>Decompresses the entry and checks its size and CRC-32.</summary>
    public byte[] ReadData(GdlLimits? limits = null)
    {
        limits ??= GdlLimits.Default;
        if (UncompressedSize > limits.MaxEntryBytes)
            throw new GdlFormatException($"entry {Name} is larger than the limit ({UncompressedSize} bytes)");
        byte[] data;
        if (Method == 0)
        {
            if (CompressedData.Length != UncompressedSize)
                throw new GdlFormatException($"stored entry {Name} has wrong size");
            data = CompressedData.ToArray();
        }
        else
        {
            data = new byte[UncompressedSize];
            using var inflate = new DeflateStream(new MemoryStream(CompressedData), CompressionMode.Decompress);
            int read = 0;
            try
            {
                while (read < data.Length)
                {
                    int n = inflate.Read(data, read, data.Length - read);
                    if (n == 0) break;
                    read += n;
                }
                if (read != data.Length || inflate.ReadByte() != -1)
                    throw new GdlFormatException($"entry {Name}: DEFLATE size does not match the header");
            }
            catch (InvalidDataException e)
            {
                throw new GdlFormatException($"entry {Name}: invalid DEFLATE data", e);
            }
        }
        if (Crc32.Compute(data) != Crc)
            throw new GdlFormatException($"entry {Name}: CRC-32 mismatch");
        return data;
    }

    /// <summary>Creates an entry the way GUI Designer 1.28.0.7 writes it: DEFLATE, DOS date 2000-01-01, "NU" extra field.</summary>
    public static KpEntry Create(string name, ReadOnlySpan<byte> data)
    {
        var compressed = new MemoryStream();
        using (var deflate = new DeflateStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(data);
        var extra = KpArchive.NameExtra(name);
        return new KpEntry
        {
            Name = name,
            Crc = Crc32.Compute(data),
            UncompressedSize = checked((uint)data.Length),
            CompressedData = compressed.ToArray(),
            LocalExtra = extra,
            CentralExtra = extra,
        };
    }
}

/// <summary>The KP container of a GDL project. The first entry is ProjectGCP; Save and Build adds a .tgz4 entry.</summary>
public sealed class KpArchive
{
    public const string ProjectEntryName = "ProjectGCP";
    public const ushort GuiDesignerDosDate = 0x2821; // 2000-01-01, observed in every sample
    const uint LocalSig = 0x0403504B, CentralSig = 0x0201504B, EndSig = 0x0605504B; // "KP\x03\x04" etc.

    public List<KpEntry> Entries { get; } = [];
    public byte[] Comment { get; set; } = [];

    public KpEntry? Find(string name) => Entries.FirstOrDefault(e => e.Name == name);

    public KpEntry ProjectEntry => Find(ProjectEntryName)
        ?? throw new GdlFormatException("container has no ProjectGCP entry");

    /// <summary>True when GUI Designer has added a build (.tgz4) entry.</summary>
    public bool IsBuilt => Entries.Any(e => e.Name.EndsWith(".tgz4", StringComparison.OrdinalIgnoreCase));

    public static KpArchive Read(string path, GdlLimits? limits = null)
    {
        limits ??= GdlLimits.Default;
        var info = new FileInfo(path);
        if (info.Length > limits.MaxFileBytes)
            throw new GdlFormatException($"file is larger than the limit ({info.Length} bytes)");
        return Read(File.ReadAllBytes(path), limits);
    }

    public static KpArchive Read(ReadOnlySpan<byte> b, GdlLimits? limits = null)
    {
        limits ??= GdlLimits.Default;
        if (b.Length > limits.MaxFileBytes)
            throw new GdlFormatException("file is larger than the limit");
        if (b.Length < 22)
            throw new GdlFormatException("file is too short for a KP container");

        int end = -1;
        for (int i = b.Length - 22; i >= Math.Max(0, b.Length - 22 - 0xFFFF); i--)
        {
            if (U32(b, i) == EndSig && i + 22 + U16(b, i + 20) == b.Length) { end = i; break; }
        }
        if (end < 0)
            throw new GdlFormatException("no KP end-of-directory record");
        if (U16(b, end + 4) != 0 || U16(b, end + 6) != 0)
            throw new GdlFormatException("multi-disk containers are not supported", end);
        int count = U16(b, end + 10);
        if (count != U16(b, end + 8) || count == 0 || count > limits.MaxEntries)
            throw new GdlFormatException($"unsupported entry count {count}", end);
        uint dirSize = U32(b, end + 12), dirOffset = U32(b, end + 16);
        if (dirOffset == 0xFFFFFFFF || (long)dirOffset + dirSize != end)
            throw new GdlFormatException("central directory does not end at the end record", end);

        var archive = new KpArchive { Comment = b.Slice(end + 22).ToArray() };
        int p = (int)dirOffset;
        long expectedLocal = 0;
        var names = new HashSet<string>(StringComparer.Ordinal);
        for (int n = 0; n < count; n++)
        {
            Need(b, p, 46, end);
            if (U32(b, p) != CentralSig) throw new GdlFormatException("bad central header signature", p);
            ushort made = U16(b, p + 4), need = U16(b, p + 6), flags = U16(b, p + 8), method = U16(b, p + 10);
            ushort time = U16(b, p + 12), date = U16(b, p + 14);
            uint crc = U32(b, p + 16), csize = U32(b, p + 20), usize = U32(b, p + 24);
            int nameLen = U16(b, p + 28), extraLen = U16(b, p + 30), commentLen = U16(b, p + 32);
            ushort disk = U16(b, p + 34), intAttr = U16(b, p + 36);
            uint extAttr = U32(b, p + 38), local = U32(b, p + 42);
            Need(b, p + 46, nameLen + extraLen + commentLen, end);
            var nameBytes = b.Slice(p + 46, nameLen);
            var centralExtra = b.Slice(p + 46 + nameLen, extraLen).ToArray();
            var comment = b.Slice(p + 46 + nameLen + extraLen, commentLen).ToArray();
            if (disk != 0) throw new GdlFormatException("multi-disk entry", p);
            if ((flags & 0x0009) != 0) throw new GdlFormatException("encrypted entries and data descriptors are not supported", p);
            if (method != 0 && method != 8) throw new GdlFormatException($"compression method {method} is not supported", p);
            if (csize == 0xFFFFFFFF || usize == 0xFFFFFFFF || local == 0xFFFFFFFF) throw new GdlFormatException("ZIP64 is not supported", p);
            if (local != expectedLocal) throw new GdlFormatException("entries are not contiguous", p);

            int l = (int)local;
            Need(b, l, 30, (int)dirOffset);
            if (U32(b, l) != LocalSig) throw new GdlFormatException("bad local header signature", l);
            int lNameLen = U16(b, l + 26), lExtraLen = U16(b, l + 28);
            if (U16(b, l + 6) != flags || U16(b, l + 8) != method || U16(b, l + 10) != time || U16(b, l + 12) != date ||
                U32(b, l + 14) != crc || U32(b, l + 18) != csize || U32(b, l + 22) != usize || U16(b, l + 4) != need ||
                !b.Slice(l + 30, lNameLen).SequenceEqual(nameBytes))
                throw new GdlFormatException("local and central headers disagree", l);
            int dataStart = l + 30 + lNameLen + lExtraLen;
            Need(b, dataStart, (int)csize, (int)dirOffset);
            var name = Encoding.UTF8.GetString(nameBytes);
            if (!names.Add(name)) throw new GdlFormatException($"duplicate entry {name}", p);
            archive.Entries.Add(new KpEntry
            {
                Name = name, VersionMadeBy = made, VersionNeeded = need, Flags = flags, Method = method,
                DosTime = time, DosDate = date, Crc = crc, UncompressedSize = usize,
                CompressedData = b.Slice(dataStart, (int)csize).ToArray(),
                LocalExtra = b.Slice(l + 30 + lNameLen, lExtraLen).ToArray(),
                CentralExtra = centralExtra, Comment = comment,
                InternalAttributes = intAttr, ExternalAttributes = extAttr,
            });
            expectedLocal = dataStart + csize;
            p += 46 + nameLen + extraLen + commentLen;
        }
        if (expectedLocal != dirOffset) throw new GdlFormatException("unexpected bytes before the central directory");
        if (archive.Entries[0].Name != ProjectEntryName) throw new GdlFormatException("ProjectGCP must be the first entry");
        return archive;
    }

    public byte[] ToBytes()
    {
        if (Entries.Count == 0 || Entries[0].Name != ProjectEntryName)
            throw new InvalidOperationException("ProjectGCP must be the first entry");
        var output = new MemoryStream();
        var offsets = new List<long>();
        Span<byte> h = stackalloc byte[46];
        foreach (var e in Entries)
        {
            offsets.Add(output.Position);
            var name = Encoding.UTF8.GetBytes(e.Name);
            h.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(h, LocalSig);
            BinaryPrimitives.WriteUInt16LittleEndian(h[4..], e.VersionNeeded);
            BinaryPrimitives.WriteUInt16LittleEndian(h[6..], e.Flags);
            BinaryPrimitives.WriteUInt16LittleEndian(h[8..], e.Method);
            BinaryPrimitives.WriteUInt16LittleEndian(h[10..], e.DosTime);
            BinaryPrimitives.WriteUInt16LittleEndian(h[12..], e.DosDate);
            BinaryPrimitives.WriteUInt32LittleEndian(h[14..], e.Crc);
            BinaryPrimitives.WriteUInt32LittleEndian(h[18..], checked((uint)e.CompressedData.Length));
            BinaryPrimitives.WriteUInt32LittleEndian(h[22..], e.UncompressedSize);
            BinaryPrimitives.WriteUInt16LittleEndian(h[26..], checked((ushort)name.Length));
            BinaryPrimitives.WriteUInt16LittleEndian(h[28..], checked((ushort)e.LocalExtra.Length));
            output.Write(h[..30]);
            output.Write(name);
            output.Write(e.LocalExtra);
            output.Write(e.CompressedData);
        }
        long dirOffset = output.Position;
        for (int i = 0; i < Entries.Count; i++)
        {
            var e = Entries[i];
            var name = Encoding.UTF8.GetBytes(e.Name);
            h.Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(h, CentralSig);
            BinaryPrimitives.WriteUInt16LittleEndian(h[4..], e.VersionMadeBy);
            BinaryPrimitives.WriteUInt16LittleEndian(h[6..], e.VersionNeeded);
            BinaryPrimitives.WriteUInt16LittleEndian(h[8..], e.Flags);
            BinaryPrimitives.WriteUInt16LittleEndian(h[10..], e.Method);
            BinaryPrimitives.WriteUInt16LittleEndian(h[12..], e.DosTime);
            BinaryPrimitives.WriteUInt16LittleEndian(h[14..], e.DosDate);
            BinaryPrimitives.WriteUInt32LittleEndian(h[16..], e.Crc);
            BinaryPrimitives.WriteUInt32LittleEndian(h[20..], checked((uint)e.CompressedData.Length));
            BinaryPrimitives.WriteUInt32LittleEndian(h[24..], e.UncompressedSize);
            BinaryPrimitives.WriteUInt16LittleEndian(h[28..], checked((ushort)name.Length));
            BinaryPrimitives.WriteUInt16LittleEndian(h[30..], checked((ushort)e.CentralExtra.Length));
            BinaryPrimitives.WriteUInt16LittleEndian(h[32..], checked((ushort)e.Comment.Length));
            BinaryPrimitives.WriteUInt16LittleEndian(h[34..], 0);
            BinaryPrimitives.WriteUInt16LittleEndian(h[36..], e.InternalAttributes);
            BinaryPrimitives.WriteUInt32LittleEndian(h[38..], e.ExternalAttributes);
            BinaryPrimitives.WriteUInt32LittleEndian(h[42..], checked((uint)offsets[i]));
            output.Write(h);
            output.Write(name);
            output.Write(e.CentralExtra);
            output.Write(e.Comment);
        }
        long dirSize = output.Position - dirOffset;
        Span<byte> end = stackalloc byte[22];
        BinaryPrimitives.WriteUInt32LittleEndian(end, EndSig);
        BinaryPrimitives.WriteUInt16LittleEndian(end[8..], (ushort)Entries.Count);
        BinaryPrimitives.WriteUInt16LittleEndian(end[10..], (ushort)Entries.Count);
        BinaryPrimitives.WriteUInt32LittleEndian(end[12..], checked((uint)dirSize));
        BinaryPrimitives.WriteUInt32LittleEndian(end[16..], checked((uint)dirOffset));
        BinaryPrimitives.WriteUInt16LittleEndian(end[20..], checked((ushort)Comment.Length));
        output.Write(end);
        output.Write(Comment);
        return output.ToArray();
    }

    /// <summary>A new unbuilt container with only ProjectGCP.</summary>
    public static KpArchive CreateProject(ReadOnlySpan<byte> projectGcp)
    {
        var archive = new KpArchive();
        archive.Entries.Add(KpEntry.Create(ProjectEntryName, projectGcp));
        return archive;
    }

    /// <summary>The "NU" extra field GUI Designer writes: "NUCX", UTF-16 character count, UTF-16LE name.</summary>
    internal static byte[] NameExtra(string name)
    {
        var utf16 = Encoding.Unicode.GetBytes(name);
        var extra = new byte[4 + 8 + utf16.Length];
        extra[0] = (byte)'N'; extra[1] = (byte)'U';
        BinaryPrimitives.WriteUInt16LittleEndian(extra.AsSpan(2), checked((ushort)(8 + utf16.Length)));
        "NUCX"u8.CopyTo(extra.AsSpan(4));
        BinaryPrimitives.WriteUInt32LittleEndian(extra.AsSpan(8), (uint)name.Length);
        utf16.CopyTo(extra, 12);
        return extra;
    }

    static ushort U16(ReadOnlySpan<byte> b, int i) => BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(i, 2));
    static uint U32(ReadOnlySpan<byte> b, int i) => BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(i, 4));

    static void Need(ReadOnlySpan<byte> b, int offset, int length, int limit)
    {
        if (offset < 0 || length < 0 || (long)offset + length > Math.Min(b.Length, limit))
            throw new GdlFormatException("truncated container", offset);
    }
}

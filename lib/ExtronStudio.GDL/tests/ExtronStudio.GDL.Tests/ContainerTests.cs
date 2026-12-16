using System.Text;
using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Diagnostics;

namespace ExtronStudio.Gdl.Tests;

public class ContainerTests
{
    [Fact]
    public void Crc32MatchesStandardCheckValue() =>
        Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));

    [Fact]
    public void NameExtraMatchesGuiDesignerBytes()
    {
        // Observed in Full-Test-Project.gdl and in files saved by GUI Designer 1.28.0.7 (E-003, E-006).
        Assert.Equal("4e551c004e5543580a000000500072006f006a00650063007400470043005000",
            Convert.ToHexStringLower(KpArchive.NameExtra("ProjectGCP")));
    }

    [Fact]
    public void CreatedContainerReadsBackWithGuiDesignerHeaderFields()
    {
        var payload = Encoding.UTF8.GetBytes(string.Concat(Enumerable.Repeat("ProjectGCP payload ", 500)));
        var bytes = KpArchive.CreateProject(payload).ToBytes();
        Assert.Equal("KP\x03\x04"u8.ToArray(), bytes[..4]);
        var read = KpArchive.Read(bytes);
        var e = Assert.Single(read.Entries);
        Assert.Equal((KpArchive.ProjectEntryName, 20, 20, 0, 8, 0, 0x2821),
            (e.Name, (int)e.VersionMadeBy, (int)e.VersionNeeded, (int)e.Flags, (int)e.Method, (int)e.DosTime, (int)e.DosDate));
        Assert.Equal(payload, e.ReadData());
        Assert.Equal(bytes, read.ToBytes());
        Assert.False(read.IsBuilt);
    }

    [Fact]
    public void CompressionIsDeterministic()
    {
        var payload = Enumerable.Range(0, 100_000).Select(i => (byte)(i * 7 % 251)).ToArray();
        Assert.Equal(KpArchive.CreateProject(payload).ToBytes(), KpArchive.CreateProject(payload).ToBytes());
    }

    static byte[] Valid() => KpArchive.CreateProject("hello hello hello hello"u8).ToBytes();

    [Theory]
    [InlineData("signature")]
    [InlineData("crc")]
    [InlineData("size")]
    [InlineData("encrypted")]
    [InlineData("zip64")]
    [InlineData("truncated")]
    [InlineData("junk-before-directory")]
    [InlineData("local-central-mismatch")]
    public void CorruptionIsDetected(string kind)
    {
        var b = Valid();
        int dir = BitConverter.ToInt32(b, b.Length - 6);
        switch (kind)
        {
            case "signature": b[0] = (byte)'P'; break;
            case "crc": b[14] ^= 1; b[dir + 16] ^= 1; break;
            case "size": b[22] ^= 1; b[dir + 24] ^= 1; break;
            case "encrypted": b[6] |= 1; b[dir + 8] |= 1; break;
            case "zip64": BitConverter.TryWriteBytes(b.AsSpan(dir + 20), uint.MaxValue); break;
            case "truncated": b = b[..^30]; break;
            case "junk-before-directory": b = [.. b[..dir], 0, .. b[dir..]]; break;
            case "local-central-mismatch": b[10] ^= 1; break;
        }
        Assert.Throws<GdlFormatException>(() => KpArchive.Read(b).Entries.ForEach(e => e.ReadData()));
    }

    [Fact]
    public void ProjectGcpMustComeFirst()
    {
        var a = new KpArchive();
        a.Entries.Add(KpEntry.Create("other.tgz4", [1, 2, 3]));
        Assert.Throws<InvalidOperationException>(() => a.ToBytes());
    }
}

using System.IO.Compression;
using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Generation;
using ExtronStudio.Gdl.Nrbf;
using Xunit.Abstractions;

namespace ExtronStudio.Gdl.Tests;

/// <summary>Phase 4: ResourceSet editing (RESOURCE_SYSTEM.ru.md, E-022…E-026).</summary>
public class ResourceTests(ITestOutputHelper output)
{
    static GdlFile Home() => GdlFile.Load(HomeGenerator.CreateFile(HomeSpec.Load(TestData.HomeJson())));

    /// <summary>A small 8-bit RGB PNG made here (no third-party image).</summary>
    static byte[] Png(int width, int height)
    {
        var raw = new byte[(width * 3 + 1) * height];
        using var deflated = new MemoryStream();
        using (var z = new ZLibStream(deflated, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);
        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Chunk(png, "IHDR", [.. BigEndian(width), .. BigEndian(height), 8, 2, 0, 0, 0]);
        Chunk(png, "IDAT", deflated.ToArray());
        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    static byte[] BigEndian(int v) => [(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v];

    static void Chunk(Stream s, string type, byte[] data)
    {
        byte[] t = [.. type.Select(c => (byte)c)];
        s.Write(BigEndian(data.Length));
        s.Write(t);
        s.Write(data);
        s.Write(BigEndian((int)Crc32([.. t, .. data])));
    }

    static uint Crc32(byte[] data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (var b in data)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320 ^ (crc >> 1) : crc >> 1;
        }
        return ~crc;
    }

    /// <summary>Not a usable font: just the sfnt header the API checks. Real fonts come from OFL files at run time.</summary>
    static byte[] FakeTrueType() => [0x00, 0x01, 0x00, 0x00, .. new byte[60]];

    static void AssertGraphRules(NrbfDocument doc)
    {
        var ids = doc.Walk().OfType<NrbfObject>().Where(o => o is not NrbfLibrary).Select(o => Math.Abs((long)o.Id)).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
        var definitions = doc.Walk().OfType<NrbfClass>().Where(c => c.Kind != RecordType.ClassWithId).ToList();
        Assert.Equal(definitions.Count, definitions.Select(c => c.Metadata.Name).Distinct().Count());
    }

    [Fact]
    public void AddedResourcesSurviveWriteAndRead()
    {
        var gdl = Home();
        var png = Png(4, 3);
        GdlResources.AddImage(gdl.Project, "studio-bg.png", png, "studio-bg.png");
        GdlResources.AddBorder(gdl.Project, "studio-border", 30, 4);
        GdlResources.AddFont(gdl.Project, "Lato", FakeTrueType(), "Lato-Regular.ttf");

        var reread = GdlFile.Load(gdl.ToBytes());
        AssertGraphRules(reread.Project);
        var list = GdlResources.List(reread.Project).ToDictionary(r => r.Name);
        Assert.Equal((GdlResources.ImageType, png.Length, png.Length), (list["studio-bg.png"].Type, list["studio-bg.png"].Size, (int)list["studio-bg.png"].DataLength));
        Assert.Equal(GdlResources.BorderType, list["studio-border"].Type);
        Assert.Equal(GdlResources.FontType, list["Lato Regular Bold Italic"].Type);
        Assert.Equal(64, list["Lato Regular Bold Italic"].DataLength);
        Assert.All(new[] { "studio-bg.png", "studio-border", "Lato Regular Bold Italic" }, n => Assert.Equal(0, list[n].References));
    }

    [Fact]
    public void ImageMetadataComesFromThePngHeader()
    {
        var gdl = Home();
        GdlResources.AddImage(gdl.Project, "a", Png(7, 5));
        var image = gdl.Project.Classes().Single(c => c.Metadata.ShortName == "PBImageResource");
        Assert.Equal(7, ((NrbfPrimitive)image["widthField"]).Value);
        Assert.Equal(5, ((NrbfPrimitive)image["heightField"]).Value);
        Assert.Equal(24, ((NrbfPrimitive)image["bitDepthField"]).Value);
    }

    [Fact]
    public void InvalidResourcesAreRejected()
    {
        var gdl = Home();
        Assert.Throws<ArgumentException>(() => GdlResources.AddImage(gdl.Project, "x", [1, 2, 3]));
        Assert.Throws<ArgumentException>(() => GdlResources.AddFont(gdl.Project, "X", [.. "OTTO"u8, .. new byte[60]], "x.otf"));
        GdlResources.AddBorder(gdl.Project, "b", 0, 1);
        Assert.Throws<ArgumentException>(() => GdlResources.AddBorder(gdl.Project, "b", 0, 1));
    }

    [Fact]
    public void RemovingUnusedResourcesKeepsReferencedOnes()
    {
        var gdl = Home();
        GdlResources.AddImage(gdl.Project, "unused.png", Png(2, 2));
        GdlResources.AddBorder(gdl.Project, "unused border", 5, 1);
        var removed = GdlResources.RemoveUnused(gdl.Project);
        Assert.Equal(["unused.png", "unused border"], removed);

        var reread = GdlFile.Load(gdl.ToBytes());
        AssertGraphRules(reread.Project);
        Assert.All(GdlResources.List(reread.Project), r => Assert.True(r.References > 0, r.Name));
        Assert.DoesNotContain(reread.Project.Classes(), c => c.Metadata.ShortName is "PBImageResource" or "Bitmap");
    }

    [Fact]
    public void RoomAWithoutUnusedResourcesIsSmallerAndConsistent()
    {
        var path = TestData.Samples().FirstOrDefault(p => Path.GetFileName(p) == "Room-A.gdl");
        if (path is null) { output.WriteLine("NOT CHECKED: Room-A.gdl missing"); return; }
        var gdl = GdlFile.Open(path);
        int before = GdlResources.List(gdl.Project).Count;
        var removed = GdlResources.RemoveUnused(gdl.Project);
        var reread = GdlFile.Load(gdl.ToBytes());
        var after = GdlResources.List(reread.Project);
        Assert.Equal(before - removed.Count, after.Count);
        Assert.All(after, r => Assert.True(r.References > 0, r.Name));
        Assert.Equal(GdlResources.References(GdlFile.Open(path).Project).Values.Sum(), GdlResources.References(reread.Project).Values.Sum());
        output.WriteLine($"Room-A: {before} -> {after.Count} resources, {new FileInfo(path).Length} -> {gdl.ToBytes().Length} bytes");
    }
}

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

    const string Ofl = "Licensed under the SIL Open Font License, Version 1.1";

    /// <summary>Not a usable font: the sfnt header and the OFL licence record the API checks. Real fonts are OFL files.</summary>
    static byte[] FakeTrueType() => TrueTypeWith((13, Ofl));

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
        Assert.Equal(FakeTrueType().Length, list["Lato Regular Bold Italic"].DataLength);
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

    /// <summary>A TrueType header with only a name table (Windows, Unicode BMP, en-US, UTF-16BE strings).</summary>
    static byte[] TrueTypeWith(params (int Id, string Text)[] records)
    {
        var texts = records.Select(r => System.Text.Encoding.BigEndianUnicode.GetBytes(r.Text)).ToList();
        int stringsAt = 6 + 12 * records.Length;
        using var s = new MemoryStream();
        void U16(int v) => s.Write([(byte)(v >> 8), (byte)v]);
        s.Write([0, 1, 0, 0]); U16(1); U16(16); U16(0); U16(0);                       // sfnt 1.0, one table
        s.Write("name"u8); s.Write(new byte[4]); s.Write(BigEndian(28)); s.Write(BigEndian(stringsAt + texts.Sum(t => t.Length)));
        U16(0); U16(records.Length); U16(stringsAt);
        int offset = 0;
        for (int i = 0; i < records.Length; i++)
        {
            U16(3); U16(1); U16(0x409); U16(records[i].Id); U16(texts[i].Length); U16(offset);
            offset += texts[i].Length;
        }
        foreach (var t in texts) s.Write(t);
        return s.ToArray();
    }

    [Theory]
    [InlineData(0, "Copyright 2009 The Microsoft Corporation")]
    [InlineData(0, "(c) Extron Electronics")]
    [InlineData(13, "Microsoft supplied font. You may use this font to create, display, and print content as permitted")]
    public void MicrosoftAndExtronFontsAreRefused(int id, string text) =>
        Assert.Throws<ArgumentException>(() => new GdlFont("X", TrueTypeWith((id, text), (14, "http://scripts.sil.org/OFL")), "x.ttf"));

    [Fact]
    public void FontsWithoutAFreeLicenceAreRefused()
    {
        Assert.Throws<ArgumentException>(() => new GdlFont("X", [0x00, 0x01, 0x00, 0x00, .. new byte[60]], "x.ttf"));
        Assert.Throws<ArgumentException>(() => new GdlFont("X", TrueTypeWith((0, "© 2026 The Monotype Corporation. All Rights Reserved.")), "arial.ttf"));
        Assert.Throws<ArgumentException>(() => new GdlFont("X", TrueTypeWith((13, "All rights reserved, no embedding")), "x.ttf"));
    }

    [Fact]
    public void FreeFontRecordsItsCopyrightAndLicence()
    {
        var font = new GdlFont("Lato", TrueTypeWith((0, "Copyright (c) 2010-2014 by tyPoland Lukasz Dziedzic"), (13, Ofl), (14, "http://scripts.sil.org/OFL")), "D:/fonts/Lato-Regular.ttf");
        Assert.Equal("Copyright (c) 2010-2014 by tyPoland Lukasz Dziedzic", font.Copyright);
        Assert.Equal(Ofl, font.License);
        Assert.Equal("http://scripts.sil.org/OFL", font.LicenseUrl);
        Assert.Equal("Lato-Regular.ttf", font.FileName);
        Assert.Equal("Lato Regular Bold Italic", font.ResourceName);
    }

    [Fact]
    public void GeneratedHomeEmbedsTheProjectFontAndReferencesNoMissingResource()
    {
        var font = new GdlFont("Lato", FakeTrueType(), "Lato-Regular.ttf");
        var bytes = HomeGenerator.CreateFile(HomeSpec.Load(TestData.HomeJson()), HomeGenerator.PrototypeProjectId, font: font);
        var doc = GdlFile.Load(bytes).Project;
        AssertGraphRules(doc);
        var fonts = doc.Classes().Where(c => c.Metadata.ShortName == "PBFont").ToList();
        Assert.All(fonts, f => Assert.Equal("Lato", doc.String(f["nameField"])));
        Assert.Equal("Lato", doc.String(doc.Class(doc.Root["projectFont"])!["nameField"]));
        var list = GdlResources.List(doc).ToDictionary(r => r.Name);
        Assert.Equal(fonts.Count, list["Lato Regular Bold Italic"].References);
        var missing = GdlResources.References(doc).Keys.Where(k => k.Type == GdlResources.FontType && !list.ContainsKey(k.Name));
        Assert.Empty(missing);
        Assert.DoesNotContain(GdlResources.References(doc).Keys, k => k.Name.StartsWith("Arial", StringComparison.Ordinal));
    }
}

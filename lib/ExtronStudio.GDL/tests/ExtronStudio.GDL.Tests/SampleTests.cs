using System.Security.Cryptography;
using ExtronStudio.Gdl.Container;
using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Nrbf;
using Xunit.Abstractions;

namespace ExtronStudio.Gdl.Tests;

/// <summary>
/// Research samples live outside Git (.research/gdl/samples or GDL_SAMPLES). Without them these tests
/// only report that nothing was checked; set GDL_REQUIRE_SAMPLES=1 to make that a failure.
/// </summary>
public class SampleTests(ITestOutputHelper output)
{
    [Fact]
    public void EverySampleRoundTripsByteForByte()
    {
        var files = TestData.Samples();
        if (files.Length == 0) { output.WriteLine("NOT CHECKED: no samples"); return; }
        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            var archive = KpArchive.Read(bytes);
            var payload = archive.ProjectEntry.ReadData();
            var doc = NrbfReader.Read(payload);
            Assert.Equal(payload, NrbfWriter.Write(doc));
            Assert.Equal(bytes, archive.ToBytes());
            var gdl = GdlFile.Open(path);
            Assert.Equal(bytes, gdl.ToBytes());
            output.WriteLine($"{Path.GetFileName(path)}: entries {archive.Entries.Count}, payload {payload.Length} " +
                $"sha {Convert.ToHexString(SHA256.HashData(payload))[..16]}, objects {doc.Objects.Count}, root {doc.Root.Metadata.ShortName}");
        }
    }

    [Fact]
    public void BuiltSampleKeepsItsBuildEntry()
    {
        var path = TestData.Samples().FirstOrDefault(p => Path.GetFileName(p) == "Home-built.gdl");
        if (path is null) { output.WriteLine("NOT CHECKED: Home-built.gdl missing"); return; }
        var gdl = GdlFile.Open(path);
        Assert.True(gdl.Archive.IsBuilt);
        Assert.Equal(2, gdl.Archive.Entries.Count);
        Assert.NotEmpty(gdl.Archive.Entries[1].ReadData());
        gdl.DropBuild();
        Assert.False(gdl.Archive.IsBuilt);
        var reread = GdlFile.Load(gdl.ToBytes());
        Assert.Single(reread.Archive.Entries);
    }

    [Fact]
    public void EditedProjectIsRecompressedAndStillReadable()
    {
        var path = TestData.Samples().FirstOrDefault(p => Path.GetFileName(p) == "Room-A.gdl");
        if (path is null) { output.WriteLine("NOT CHECKED: Room-A.gdl missing"); return; }
        var gdl = GdlFile.Open(path);
        var name = (NrbfString)gdl.Project.Resolve(gdl.Project.Root["nameField"]);
        name.Value = "Комната А";
        var reread = GdlFile.Load(gdl.ToBytes());
        Assert.Equal("Комната А", reread.Project.String(reread.Project.Root["nameField"]));
    }

    [Fact]
    public void RandomMutationsOfARealPayloadFailOnlyWithFormatErrors()
    {
        var path = TestData.Samples().FirstOrDefault(p => Path.GetFileName(p) == "Home.prev-synthetic.gdl");
        if (path is null) { output.WriteLine("NOT CHECKED: Home.prev-synthetic.gdl missing"); return; }
        var payload = KpArchive.Read(File.ReadAllBytes(path)).ProjectEntry.ReadData();
        var rng = new Random(4);
        int accepted = 0;
        for (int i = 0; i < 1500; i++)
        {
            var b = (byte[])payload.Clone();
            for (int k = rng.Next(1, 4); k > 0; k--) b[rng.Next(b.Length)] = (byte)rng.Next(256);
            try { NrbfWriter.Write(NrbfReader.Read(b)); accepted++; }
            catch (GdlFormatException) { }
        }
        output.WriteLine($"accepted {accepted} of 1500 mutated payloads, the rest raised GdlFormatException");
    }

#if NRBF_ORACLE
    [Fact]
    public void OracleAgreesOnEverySampleAndOnOurOutput()
    {
        var files = TestData.Samples();
        if (files.Length == 0) { output.WriteLine("NOT CHECKED: no samples"); return; }
        foreach (var path in files)
        {
            var payload = KpArchive.Read(File.ReadAllBytes(path)).ProjectEntry.ReadData();
            var ours = NrbfReader.Read(payload);
            var written = NrbfWriter.Write(ours);
            var oracle = System.Formats.Nrbf.NrbfDecoder.Decode(new MemoryStream(written), out var map);
            var root = Assert.IsAssignableFrom<System.Formats.Nrbf.ClassRecord>(oracle);
            Assert.Equal(ours.Root.TypeName, root.TypeName.FullName);
            Assert.Equal(ours.String(ours.Root["nameField"]), root.GetString("nameField"));
            // Same objects per type: the oracle map also holds the BinaryLibrary records.
            Assert.Equal(ours.Objects.Count + ours.Libraries.Count, map.Count);
            var oracleTypes = map.Values.OfType<System.Formats.Nrbf.ClassRecord>()
                .GroupBy(c => c.TypeName.FullName).ToDictionary(g => g.Key, g => g.Count());
            var ourTypes = ours.Objects.Values.OfType<NrbfClass>()
                .GroupBy(c => c.TypeName).ToDictionary(g => g.Key, g => g.Count());
            Assert.Equal(ourTypes.OrderBy(p => p.Key, StringComparer.Ordinal), oracleTypes.OrderBy(p => p.Key, StringComparer.Ordinal));
            var oracleStrings = map.Values.OfType<System.Formats.Nrbf.PrimitiveTypeRecord<string>>().Select(s => s.Value).Order(StringComparer.Ordinal);
            var ourStrings = ours.Objects.Values.OfType<NrbfString>().Select(s => s.Value).Order(StringComparer.Ordinal);
            Assert.Equal(ourStrings, oracleStrings);
            output.WriteLine($"{Path.GetFileName(path)}: oracle records {map.Count}, ours {ours.Objects.Count}+{ours.Libraries.Count} libs, {ourTypes.Count} class types agree");
        }
    }
#endif
}

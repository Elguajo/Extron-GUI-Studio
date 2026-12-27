using ExtronStudio.Gdl.Diagnostics;
using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Tests;

public class NrbfTests
{
    [Fact]
    public void SmallDocumentRoundTripsByteForByte()
    {
        var first = NrbfWriter.Write(TestData.SmallDocument());
        var doc = NrbfReader.Read(first);
        Assert.Equal(first, NrbfWriter.Write(doc));
        Assert.Equal("Lab.Root", doc.Root.TypeName);
        Assert.Equal("Переговорная Ё — 1", doc.String(doc.Root["name"]));
        Assert.Equal("Ж", ((NrbfPrimitive)doc.Root["text"]).Value);
        Assert.Equal(0x8000000000000001UL, ((NrbfPrimitive)doc.Root["when"]).Value);
        Assert.True(double.IsNaN((double)((NrbfPrimitive)doc.Class(doc.Root["other"])!["y"]).Value));
        var items = doc.Array(doc.Root["items"])!;
        Assert.Equal(6, items.TotalLength);
        Assert.Equal([1, 2, 3], doc.Array(doc.Root["bytes"])!.PrimitiveData);
        Assert.Same(doc.Class(doc.Root["point"])!.Metadata, doc.Class(doc.Root["other"])!.Metadata);
    }

#if NRBF_ORACLE
    [Fact]
    public void OracleDecodesSmallDocument()
    {
        var root = System.Formats.Nrbf.NrbfDecoder.DecodeClassRecord(new MemoryStream(NrbfWriter.Write(TestData.SmallDocument())));
        Assert.Equal("Lab.Root", root.TypeName.FullName);
        Assert.Equal("Переговорная Ё — 1", root.GetString("name"));
        Assert.Equal(1280, root.GetClassRecord("sys")!.GetInt32("width"));
    }
#endif

    static NrbfDocument Mutated(Action<NrbfDocument> change)
    {
        var doc = NrbfReader.Read(NrbfWriter.Write(TestData.SmallDocument()));
        change(doc);
        return doc;
    }

    public static TheoryData<string> InvalidGraphs => new()
    {
        "duplicate-id", "dangling-reference", "metadata-after-use", "value-count", "primitive-type",
        "array-count", "missing-library", "missing-root", "mirrored-id",
    };

    [Theory]
    [MemberData(nameof(InvalidGraphs))]
    public void WriterRejectsInvalidGraphs(string kind)
    {
        var doc = Mutated(d =>
        {
            var root = d.Root;
            switch (kind)
            {
                case "duplicate-id": ((NrbfString)root["name"]).Id = 6; break;
                case "dangling-reference": root["items"] = new NrbfReference(99); break;
                case "metadata-after-use":
                    (root["point"], root["other"]) = (root["other"], root["point"]); break;
                case "value-count":
                    d.Records[1] = new NrbfClass { Id = 1, Kind = root.Kind, MetadataId = 1, Metadata = root.Metadata, Values = root.Values[..^1] };
                    break;
                case "primitive-type": root["flag"] = new NrbfPrimitive(PrimitiveType.Int32, 1); break;
                case "array-count": d.Array(root["items"])!.Lengths = [7]; break;
                case "missing-library": d.Records.RemoveAt(0); break;
                case "missing-root": d.Header = d.Header with { RootId = 42 }; break;
                case "mirrored-id": ((NrbfString)root["name"]).Id = -6; break; // object 6 exists (E-018)
            }
        });
        Assert.Throws<GdlFormatException>(() => NrbfWriter.Write(doc));
    }

    [Fact]
    public void ReaderRejectsTruncationAtEveryOffset()
    {
        var bytes = NrbfWriter.Write(TestData.SmallDocument());
        for (int n = 0; n < bytes.Length; n++)
            Assert.Throws<GdlFormatException>(() => NrbfReader.Read(bytes[..n]));
    }

    [Fact]
    public void ReaderRejectsTrailingData() =>
        Assert.Throws<GdlFormatException>(() => NrbfReader.Read([.. NrbfWriter.Write(TestData.SmallDocument()), 0]));

    [Fact]
    public void LimitsStopHugeLengthsAndDeepNesting()
    {
        // ArraySinglePrimitive with a 2^30 length: rejected by the limit before any allocation.
        byte[] huge = [0, 1, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 1, 0, 0, 0, 0, 0, 0, 0,
                       15, 1, 0, 0, 0, 0, 0, 0, 0x40, 2];
        Assert.Throws<GdlFormatException>(() => NrbfReader.Read(huge));

        // A chain of nested Object arrays deeper than MaxDepth.
        var deep = new List<byte> { 0, 1, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 1, 0, 0, 0, 0, 0, 0, 0 };
        for (int i = 1; i <= 50; i++) deep.AddRange([16, (byte)i, 0, 0, 0, 1, 0, 0, 0]);
        Assert.Throws<GdlFormatException>(() => NrbfReader.Read([.. deep], GdlLimits.Default with { MaxDepth = 20 }));
    }

    [Fact]
    public void RandomMutationsFailOnlyWithFormatErrors()
    {
        var bytes = NrbfWriter.Write(TestData.SmallDocument());
        var rng = new Random(1004);
        for (int i = 0; i < 3000; i++)
        {
            var b = (byte[])bytes.Clone();
            for (int k = rng.Next(1, 4); k > 0; k--) b[rng.Next(b.Length)] = (byte)rng.Next(256);
            try { NrbfWriter.Write(NrbfReader.Read(b)); }
            catch (GdlFormatException) { }
        }
    }
}

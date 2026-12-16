using ExtronStudio.Gdl.Nrbf;

namespace ExtronStudio.Gdl.Tests;

/// <summary>Locates research samples (outside Git) and builds small graphs by hand.</summary>
static class TestData
{
    /// <summary>GDL_SAMPLES, or .research/gdl/samples found by walking up from the test binaries.</summary>
    public static string? SamplesDirectory()
    {
        var env = Environment.GetEnvironmentVariable("GDL_SAMPLES");
        if (!string.IsNullOrEmpty(env)) return Directory.Exists(env) ? env : throw new DirectoryNotFoundException(env);
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var candidate = Path.Combine(d.FullName, ".research", "gdl", "samples");
            if (Directory.Exists(candidate)) return candidate;
        }
        if (Environment.GetEnvironmentVariable("GDL_REQUIRE_SAMPLES") == "1")
            throw new DirectoryNotFoundException("samples are required but were not found");
        return null;
    }

    /// <summary>studio/extron/home.json from the repository (tracked in Git).</summary>
    public static string HomeJson()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var candidate = Path.Combine(d.FullName, "studio", "extron", "home.json");
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException("studio/extron/home.json not found above the test binaries");
    }

    public static string[] Samples() => SamplesDirectory() is { } dir
        ? Directory.GetFiles(dir, "*.gdl", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToArray()
        : [];

    /// <summary>A small graph using every record kind the writer supports.</summary>
    public static NrbfDocument SmallDocument()
    {
        var lib = new NrbfLibrary { Id = 2, Name = "Lab, Version=1.0.0.0, Culture=neutral, PublicKeyToken=null" };
        var pointMeta = new ClassMetadata
        {
            Name = "Lab.Point", MemberNames = ["x", "y"],
            MemberTypes = [MemberType.Of(PrimitiveType.Int32), MemberType.Of(PrimitiveType.Double)], LibraryId = 2,
        };
        var rootMeta = new ClassMetadata
        {
            Name = "Lab.Root",
            MemberNames = ["name", "point", "other", "items", "bytes", "flag", "when", "text", "missing", "sys"],
            MemberTypes =
            [
                MemberType.String, MemberType.Class("Lab.Point", 2), MemberType.Class("Lab.Point", 2), MemberType.Object,
                MemberType.PrimitiveArray(PrimitiveType.Byte), MemberType.Of(PrimitiveType.Boolean),
                MemberType.Of(PrimitiveType.DateTime), MemberType.Of(PrimitiveType.Char), MemberType.Object,
                MemberType.SystemClass("System.Drawing.Size"),
            ],
            LibraryId = 2,
        };
        var sizeMeta = new ClassMetadata
        {
            Name = "System.Drawing.Size", MemberNames = ["width", "height"],
            MemberTypes = [MemberType.Of(PrimitiveType.Int32), MemberType.Of(PrimitiveType.Int32)],
        };
        var point = new NrbfClass
        {
            Id = -3, Kind = RecordType.ClassWithMembersAndTypes, MetadataId = -3, Metadata = pointMeta,
            Values = [new NrbfPrimitive(PrimitiveType.Int32, 7), new NrbfPrimitive(PrimitiveType.Double, 1.5)],
        };
        var other = new NrbfClass
        {
            Id = -4, Kind = RecordType.ClassWithId, MetadataId = -3, Metadata = pointMeta,
            Values = [new NrbfPrimitive(PrimitiveType.Int32, -1), new NrbfPrimitive(PrimitiveType.Double, double.NaN)],
        };
        var root = new NrbfClass
        {
            Id = 1, Kind = RecordType.ClassWithMembersAndTypes, MetadataId = 1, Metadata = rootMeta,
            Values =
            [
                new NrbfString { Id = 5, Value = "Переговорная Ё — 1" }, point, other, new NrbfReference(6), new NrbfReference(7),
                new NrbfPrimitive(PrimitiveType.Boolean, true), new NrbfPrimitive(PrimitiveType.DateTime, 0x8000000000000001UL),
                new NrbfPrimitive(PrimitiveType.Char, "Ж"), NrbfNull.Instance,
                new NrbfClass
                {
                    Id = -8, Kind = RecordType.SystemClassWithMembersAndTypes, MetadataId = -8, Metadata = sizeMeta,
                    Values = [new NrbfPrimitive(PrimitiveType.Int32, 1280), new NrbfPrimitive(PrimitiveType.Int32, 800)],
                },
            ],
        };
        var items = new NrbfArray
        {
            Id = 6, Kind = RecordType.ArraySingleObject, Lengths = [6], ElementType = MemberType.Object,
            Items = [new NrbfReference(5), new NrbfNullMultiple(3, true), new NrbfString { Id = 9, Value = "" },
                     new NrbfPrimitiveTyped { Value = new NrbfPrimitive(PrimitiveType.UInt16, (ushort)8101) }],
        };
        var bytes = new NrbfArray
        {
            Id = 7, Kind = RecordType.ArraySinglePrimitive, Lengths = [3], ElementType = MemberType.Of(PrimitiveType.Byte),
            PrimitiveData = [1, 2, 3],
        };
        var doc = new NrbfDocument { Header = new NrbfHeader(1) };
        doc.Records.AddRange([lib, root, items, bytes]);
        return doc;
    }
}

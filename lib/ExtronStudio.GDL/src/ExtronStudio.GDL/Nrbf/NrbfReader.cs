using System.Buffers.Binary;
using System.Text;
using ExtronStudio.Gdl.Diagnostics;

namespace ExtronStudio.Gdl.Nrbf;

/// <summary>
/// Reads an MS-NRBF stream into an <see cref="NrbfDocument"/> without creating CLR objects or loading types.
/// Every length, count and nesting depth is bounded by <see cref="GdlLimits"/>.
/// </summary>
public sealed class NrbfReader
{
    static readonly UTF8Encoding Utf8 = new(false, true);

    readonly byte[] data;
    readonly GdlLimits limits;
    int pos;
    int recordCount;
    readonly Dictionary<int, NrbfObject> objects = [];
    readonly Dictionary<int, NrbfLibrary> libraries = [];
    readonly Dictionary<int, NrbfClass> metadataOwners = [];
    readonly List<(int Id, int Offset)> references = [];
    readonly List<(int LibraryId, int Offset)> libraryUses = [];

    NrbfReader(byte[] data, GdlLimits limits) { this.data = data; this.limits = limits; }

    public static NrbfDocument Read(byte[] payload, GdlLimits? limits = null)
    {
        try
        {
            return new NrbfReader(payload, limits ?? GdlLimits.Default).ReadDocument();
        }
        catch (Exception e) when (e is OverflowException or ArgumentException or DecoderFallbackException or IndexOutOfRangeException)
        {
            throw new GdlFormatException("malformed NRBF: " + e.Message, e);
        }
    }

    NrbfDocument ReadDocument()
    {
        if (U8() != (byte)RecordType.SerializedStreamHeader) throw Fail("stream does not start with SerializedStreamHeader");
        var header = new NrbfHeader(I32(), I32(), I32(), I32());
        if (header.MajorVersion != 1 || header.MinorVersion != 0) throw Fail("unsupported NRBF version");
        var doc = new NrbfDocument { Header = header };
        while (true)
        {
            if (pos < data.Length && data[pos] == (byte)RecordType.MessageEnd) { pos++; break; }
            var r = ReadRecord(0, topLevel: true);
            doc.Records.Add(r);
        }
        if (pos != data.Length) throw Fail("data after MessageEnd");
        foreach (var (id, offset) in references)
            if (!objects.ContainsKey(id)) throw new GdlFormatException($"reference to missing object {id}", offset);
        foreach (var (id, offset) in libraryUses)
            if (!libraries.ContainsKey(id)) throw new GdlFormatException($"reference to missing library {id}", offset);
        if (!objects.TryGetValue(header.RootId, out var root) || root is not NrbfClass)
            throw Fail($"root object {header.RootId} is missing");
        return doc;
    }

    NrbfRecord ReadRecord(int depth, bool topLevel = false)
    {
        if (depth > limits.MaxDepth) throw Fail("nesting is too deep");
        if (++recordCount > limits.MaxRecords) throw Fail("too many records");
        int start = pos;
        var type = (RecordType)U8();
        switch (type)
        {
            case RecordType.BinaryLibrary:
            {
                var lib = new NrbfLibrary { Id = I32(), Name = Text() };
                if (!libraries.TryAdd(lib.Id, lib)) throw new GdlFormatException($"duplicate library id {lib.Id}", start);
                if (topLevel) return lib;
                var next = ReadRecord(depth);
                (next.PrecedingLibraries ??= []).Insert(0, lib);
                return next;
            }
            case RecordType.BinaryObjectString:
                return Register(new NrbfString { Id = I32(), Value = Text() }, start);
            case RecordType.MemberReference:
            {
                var r = new NrbfReference(I32());
                references.Add((r.IdRef, start));
                return r;
            }
            case RecordType.ObjectNull:
                return new NrbfNull();
            case RecordType.ObjectNullMultiple256:
                return new NrbfNullMultiple(U8(), true);
            case RecordType.ObjectNullMultiple:
            {
                int n = I32();
                if (n <= 0) throw new GdlFormatException("invalid null count", start);
                return new NrbfNullMultiple(n, false);
            }
            case RecordType.MemberPrimitiveTyped:
            {
                var p = (PrimitiveType)U8();
                return new NrbfPrimitiveTyped { Value = new NrbfPrimitive(p, Primitive(p)) };
            }
            case RecordType.ClassWithId:
            {
                int id = I32(), metadataId = I32();
                if (!metadataOwners.TryGetValue(metadataId, out var owner))
                    throw new GdlFormatException($"ClassWithId refers to unknown metadata {metadataId}", start);
                var c = new NrbfClass
                {
                    Id = id, Kind = type, MetadataId = metadataId, Metadata = owner.Metadata,
                    Values = new NrbfValue[owner.Metadata.MemberNames.Count],
                };
                Register(c, start);
                ReadMembers(c, depth);
                return c;
            }
            case RecordType.SystemClassWithMembers:
            case RecordType.ClassWithMembers:
            case RecordType.SystemClassWithMembersAndTypes:
            case RecordType.ClassWithMembersAndTypes:
            {
                int id = I32();
                string name = Text();
                int count = I32();
                if (count < 0 || count > limits.MaxMembers) throw new GdlFormatException("member count out of range", start);
                var names = new string[count];
                for (int i = 0; i < count; i++) names[i] = Text();
                if (names.Distinct().Count() != count) throw new GdlFormatException("duplicate member names", start);
                MemberType[]? types = null;
                if (type is RecordType.SystemClassWithMembersAndTypes or RecordType.ClassWithMembersAndTypes)
                {
                    var kinds = new BinaryType[count];
                    for (int i = 0; i < count; i++) kinds[i] = (BinaryType)U8();
                    types = new MemberType[count];
                    for (int i = 0; i < count; i++) types[i] = AdditionalInfo(kinds[i], start);
                }
                int? library = null;
                if (type is RecordType.ClassWithMembers or RecordType.ClassWithMembersAndTypes)
                {
                    library = I32();
                    libraryUses.Add((library.Value, start));
                }
                var c = new NrbfClass
                {
                    Id = id, Kind = type, MetadataId = id,
                    Metadata = new ClassMetadata { Name = name, MemberNames = names, MemberTypes = types, LibraryId = library },
                    Values = new NrbfValue[count],
                };
                Register(c, start);
                metadataOwners[id] = c;
                ReadMembers(c, depth);
                return c;
            }
            case RecordType.ArraySinglePrimitive:
            {
                int id = I32(), length = Length();
                var p = (PrimitiveType)U8();
                var a = new NrbfArray { Id = id, Kind = type, Lengths = [length], ElementType = MemberType.Of(p) };
                Register(a, start);
                a.PrimitiveData = PrimitiveRun(p, length);
                return a;
            }
            case RecordType.ArraySingleObject:
            case RecordType.ArraySingleString:
            {
                int id = I32(), length = Length();
                var a = new NrbfArray
                {
                    Id = id, Kind = type, Lengths = [length],
                    ElementType = type == RecordType.ArraySingleObject ? MemberType.Object : MemberType.String,
                };
                Register(a, start);
                a.Items = Elements(length, depth);
                return a;
            }
            case RecordType.BinaryArray:
            {
                int id = I32();
                var arrayType = (BinaryArrayType)U8();
                if (arrayType > BinaryArrayType.RectangularOffset) throw new GdlFormatException("unknown BinaryArrayType", start);
                int rank = I32();
                if (rank < 1 || rank > 32) throw new GdlFormatException("array rank out of range", start);
                var lengths = new int[rank];
                for (int i = 0; i < rank; i++) lengths[i] = Length();
                int[]? lower = null;
                if (arrayType is BinaryArrayType.SingleOffset or BinaryArrayType.JaggedOffset or BinaryArrayType.RectangularOffset)
                {
                    lower = new int[rank];
                    for (int i = 0; i < rank; i++) lower[i] = I32();
                }
                var element = AdditionalInfo((BinaryType)U8(), start);
                var a = new NrbfArray { Id = id, Kind = type, ArrayType = arrayType, Lengths = lengths, LowerBounds = lower, ElementType = element };
                Register(a, start);
                long total = a.TotalLength;
                if (total > limits.MaxArrayLength) throw new GdlFormatException("array is too long", start);
                if (element.Kind == BinaryType.Primitive) a.PrimitiveData = PrimitiveRun(element.Primitive, (int)total);
                else a.Items = Elements((int)total, depth);
                return a;
            }
            default:
                throw new GdlFormatException($"unsupported record type {(int)type}", start);
        }
    }

    void ReadMembers(NrbfClass c, int depth)
    {
        var types = c.Metadata.MemberTypes;
        for (int i = 0; i < c.Values.Length; i++)
        {
            if (types is not null && types[i].Kind == BinaryType.Primitive)
            {
                var p = types[i].Primitive;
                c.Values[i] = new NrbfPrimitive(p, Primitive(p));
            }
            else
            {
                int at = pos;
                var r = ReadRecord(depth + 1);
                if (r is NrbfNullMultiple) throw new GdlFormatException("ObjectNullMultiple is not a valid member value", at);
                c.Values[i] = r;
            }
        }
    }

    List<NrbfRecord> Elements(int length, int depth)
    {
        var items = new List<NrbfRecord>();
        int remaining = length;
        while (remaining > 0)
        {
            int at = pos;
            var r = ReadRecord(depth + 1);
            int step = r is NrbfNullMultiple m ? m.Count : 1;
            if (step <= 0 || step > remaining) throw new GdlFormatException("null run exceeds the array length", at);
            items.Add(r);
            remaining -= step;
        }
        return items;
    }

    MemberType AdditionalInfo(BinaryType kind, int at) => kind switch
    {
        BinaryType.Primitive or BinaryType.PrimitiveArray => new MemberType(kind, CheckPrimitive((PrimitiveType)U8(), at)),
        BinaryType.SystemClass => MemberType.SystemClass(Text()),
        BinaryType.Class => ClassInfo(),
        BinaryType.String or BinaryType.Object or BinaryType.ObjectArray or BinaryType.StringArray => new MemberType(kind),
        _ => throw new GdlFormatException($"unknown BinaryType {(int)kind}", at),
    };

    MemberType ClassInfo()
    {
        int at = pos;
        var name = Text();
        int lib = I32();
        libraryUses.Add((lib, at));
        return MemberType.Class(name, lib);
    }

    static PrimitiveType CheckPrimitive(PrimitiveType p, int at) =>
        p is PrimitiveType.Null or PrimitiveType.String || !Enum.IsDefined(p) || p == (PrimitiveType)4
            ? throw new GdlFormatException($"invalid primitive type {(int)p}", at) : p;

    object Primitive(PrimitiveType p)
    {
        switch (CheckPrimitive(p, pos))
        {
            case PrimitiveType.Boolean:
                return U8() switch { 0 => false, 1 => true, _ => throw Fail("invalid Boolean") };
            case PrimitiveType.Byte: return U8();
            case PrimitiveType.SByte: return (sbyte)U8();
            case PrimitiveType.Char: return Char();
            case PrimitiveType.Decimal: return Text();
            case PrimitiveType.Double: return BinaryPrimitives.ReadDoubleLittleEndian(Take(8));
            case PrimitiveType.Single: return BinaryPrimitives.ReadSingleLittleEndian(Take(4));
            case PrimitiveType.Int16: return BinaryPrimitives.ReadInt16LittleEndian(Take(2));
            case PrimitiveType.UInt16: return BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
            case PrimitiveType.Int32: return I32();
            case PrimitiveType.UInt32: return BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
            case PrimitiveType.Int64:
            case PrimitiveType.TimeSpan: return BinaryPrimitives.ReadInt64LittleEndian(Take(8));
            case PrimitiveType.UInt64:
            case PrimitiveType.DateTime: return BinaryPrimitives.ReadUInt64LittleEndian(Take(8));
            default: throw Fail($"invalid primitive type {(int)p}");
        }
    }

    /// <summary>Raw bytes of <paramref name="count"/> untyped primitives, validated element by element.</summary>
    byte[] PrimitiveRun(PrimitiveType p, int count)
    {
        CheckPrimitive(p, pos);
        int size = Size(p);
        int start = pos;
        if (size > 0)
        {
            Take(checked(size * count));
            if (p == PrimitiveType.Boolean)
                foreach (var b in data.AsSpan(start, count)) if (b > 1) throw Fail("invalid Boolean");
        }
        else
        {
            for (int i = 0; i < count; i++) Primitive(p);
        }
        return data.AsSpan(start, pos - start).ToArray();
    }

    internal static int Size(PrimitiveType p) => p switch
    {
        PrimitiveType.Boolean or PrimitiveType.Byte or PrimitiveType.SByte => 1,
        PrimitiveType.Int16 or PrimitiveType.UInt16 => 2,
        PrimitiveType.Int32 or PrimitiveType.UInt32 or PrimitiveType.Single => 4,
        PrimitiveType.Int64 or PrimitiveType.UInt64 or PrimitiveType.Double or PrimitiveType.TimeSpan or PrimitiveType.DateTime => 8,
        _ => 0, // Char and Decimal have variable length
    };

    string Char()
    {
        byte lead = data.Length > pos ? data[pos] : throw Fail("truncated");
        int n = lead < 0x80 ? 1 : lead >= 0xF0 ? 4 : lead >= 0xE0 ? 3 : lead >= 0xC0 ? 2 : throw Fail("invalid Char");
        return Utf8.GetString(Take(n));
    }

    string Text()
    {
        int length = 0;
        for (int shift = 0; ; shift += 7)
        {
            if (shift > 28) throw Fail("invalid string length");
            byte b = U8();
            length |= (b & 0x7F) << shift;
            if (b < 0x80) break;
        }
        if (length < 0 || length > limits.MaxStringBytes) throw Fail("string is too long");
        return Utf8.GetString(Take(length));
    }

    int Length()
    {
        int n = I32();
        if (n < 0 || n > limits.MaxArrayLength) throw Fail("array length out of range");
        return n;
    }

    T Register<T>(T o, int offset) where T : NrbfObject
    {
        if (!objects.TryAdd(o.Id, o)) throw new GdlFormatException($"duplicate object id {o.Id}", offset);
        return o;
    }

    ReadOnlySpan<byte> Take(int n)
    {
        if (n < 0 || n > data.Length - pos) throw Fail("truncated NRBF stream");
        var s = data.AsSpan(pos, n);
        pos += n;
        return s;
    }

    byte U8() => Take(1)[0];
    int I32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));
    GdlFormatException Fail(string message) => new(message, pos);
}

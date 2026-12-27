namespace ExtronStudio.Gdl.Nrbf;

/// <summary>MS-NRBF 2.1.2.1 RecordTypeEnumeration.</summary>
public enum RecordType : byte
{
    SerializedStreamHeader = 0,
    ClassWithId = 1,
    SystemClassWithMembers = 2,
    ClassWithMembers = 3,
    SystemClassWithMembersAndTypes = 4,
    ClassWithMembersAndTypes = 5,
    BinaryObjectString = 6,
    BinaryArray = 7,
    MemberPrimitiveTyped = 8,
    MemberReference = 9,
    ObjectNull = 10,
    MessageEnd = 11,
    BinaryLibrary = 12,
    ObjectNullMultiple256 = 13,
    ObjectNullMultiple = 14,
    ArraySinglePrimitive = 15,
    ArraySingleObject = 16,
    ArraySingleString = 17,
}

/// <summary>MS-NRBF 2.1.2.2 BinaryTypeEnumeration.</summary>
public enum BinaryType : byte
{
    Primitive = 0, String = 1, Object = 2, SystemClass = 3, Class = 4, ObjectArray = 5, StringArray = 6, PrimitiveArray = 7,
}

/// <summary>MS-NRBF 2.1.2.3 PrimitiveTypeEnumeration.</summary>
public enum PrimitiveType : byte
{
    Boolean = 1, Byte = 2, Char = 3, Decimal = 5, Double = 6, Int16 = 7, Int32 = 8, Int64 = 9, SByte = 10,
    Single = 11, TimeSpan = 12, DateTime = 13, UInt16 = 14, UInt32 = 15, UInt64 = 16, Null = 17, String = 18,
}

/// <summary>MS-NRBF 2.4.1.1 BinaryArrayTypeEnumeration.</summary>
public enum BinaryArrayType : byte
{
    Single = 0, Jagged = 1, Rectangular = 2, SingleOffset = 3, JaggedOffset = 4, RectangularOffset = 5,
}

/// <summary>Type of one class member or array element (BinaryType plus its additional info).</summary>
public readonly record struct MemberType(BinaryType Kind, PrimitiveType Primitive = 0, string? ClassName = null, int LibraryId = 0)
{
    public static MemberType Of(PrimitiveType p) => new(BinaryType.Primitive, p);
    public static readonly MemberType String = new(BinaryType.String);
    public static readonly MemberType Object = new(BinaryType.Object);
    public static MemberType SystemClass(string name) => new(BinaryType.SystemClass, ClassName: name);
    public static MemberType Class(string name, int libraryId) => new(BinaryType.Class, ClassName: name, LibraryId: libraryId);
    public static MemberType PrimitiveArray(PrimitiveType p) => new(BinaryType.PrimitiveArray, p);
}

/// <summary>Class name, member names and (for the "WithMembersAndTypes" records) member types.</summary>
public sealed class ClassMetadata
{
    public required string Name { get; init; }
    public required IReadOnlyList<string> MemberNames { get; init; }
    /// <summary>Null for ClassWithMembers / SystemClassWithMembers, which carry no type information.</summary>
    public IReadOnlyList<MemberType>? MemberTypes { get; init; }
    /// <summary>Library of a non-system class; null for System classes.</summary>
    public int? LibraryId { get; init; }

    public int IndexOf(string member)
    {
        for (int i = 0; i < MemberNames.Count; i++)
            if (MemberNames[i] == member) return i;
        return -1;
    }

    /// <summary>Last component of the type name, without generic arguments.</summary>
    public string ShortName
    {
        get
        {
            var n = Name;
            int g = n.IndexOf('`');
            if (g >= 0) n = n[..g];
            int dot = n.LastIndexOf('.');
            return dot >= 0 ? n[(dot + 1)..] : n;
        }
    }
}

/// <summary>A value in the stream: an inline primitive member or a record.</summary>
public abstract class NrbfValue { }

/// <summary>An untyped primitive written inline (class member of primitive type).</summary>
public sealed class NrbfPrimitive(PrimitiveType type, object value) : NrbfValue
{
    public PrimitiveType Type { get; } = type;
    /// <summary>bool, byte, sbyte, short, ushort, int, uint, long, ulong, float, double, or string (Char, Decimal).
    /// DateTime is the raw 64-bit value including Kind bits; TimeSpan is ticks.</summary>
    public object Value { get; set; } = value;
    public override string ToString() => $"{Type}:{Value}";
}

/// <summary>Any record in the stream.</summary>
public abstract class NrbfRecord : NrbfValue
{
    public abstract RecordType RecordType { get; }

    /// <summary>BinaryLibrary records written immediately before this record when it appears inside a class or array.</summary>
    public List<NrbfLibrary>? PrecedingLibraries { get; set; }
}

/// <summary>A record that has an object id (its own or, for libraries, a library id).</summary>
public abstract class NrbfObject : NrbfRecord
{
    public int Id { get; set; }
}

public sealed class NrbfLibrary : NrbfObject
{
    public override RecordType RecordType => RecordType.BinaryLibrary;
    public required string Name { get; set; }
}

public sealed class NrbfString : NrbfObject
{
    public override RecordType RecordType => RecordType.BinaryObjectString;
    public required string Value { get; set; }
    public override string ToString() => Value;
}

public sealed class NrbfClass : NrbfObject
{
    /// <summary>ClassWithId, SystemClassWithMembers, ClassWithMembers, SystemClassWithMembersAndTypes or ClassWithMembersAndTypes.</summary>
    public RecordType Kind { get; set; }
    public override RecordType RecordType => Kind;
    public required ClassMetadata Metadata { get; set; }
    /// <summary>For ClassWithId: the object id whose record defined the metadata.</summary>
    public int MetadataId { get; set; }
    /// <summary>One value per member, in metadata order.</summary>
    public required NrbfValue[] Values { get; init; }

    public string TypeName => Metadata.Name;

    public NrbfValue this[string member]
    {
        get
        {
            int i = Metadata.IndexOf(member);
            if (i < 0) throw new KeyNotFoundException($"{Metadata.Name} has no member {member}");
            return Values[i];
        }
        set
        {
            int i = Metadata.IndexOf(member);
            if (i < 0) throw new KeyNotFoundException($"{Metadata.Name} has no member {member}");
            Values[i] = value;
        }
    }

    public bool Has(string member) => Metadata.IndexOf(member) >= 0;
    public override string ToString() => $"{Metadata.ShortName}#{Id}";
}

public sealed class NrbfArray : NrbfObject
{
    /// <summary>BinaryArray, ArraySinglePrimitive, ArraySingleObject or ArraySingleString.</summary>
    public RecordType Kind { get; set; }
    public override RecordType RecordType => Kind;
    public BinaryArrayType ArrayType { get; set; } = BinaryArrayType.Single;
    public required int[] Lengths { get; set; }
    public int[]? LowerBounds { get; set; }
    public MemberType ElementType { get; set; }
    /// <summary>Elements of a non-primitive array; ObjectNullMultiple records stand for several nulls.</summary>
    public List<NrbfRecord>? Items { get; set; }
    /// <summary>Raw little-endian elements of a primitive array, exactly as in the stream.</summary>
    public byte[]? PrimitiveData { get; set; }

    public long TotalLength => Lengths.Aggregate(1L, (a, n) => a * n);
    public override string ToString() => $"{Kind}#{Id}[{TotalLength}]";
}

public sealed class NrbfPrimitiveTyped : NrbfRecord
{
    public override RecordType RecordType => RecordType.MemberPrimitiveTyped;
    public required NrbfPrimitive Value { get; set; }
}

public sealed class NrbfReference(int idRef) : NrbfRecord
{
    public override RecordType RecordType => RecordType.MemberReference;
    public int IdRef { get; set; } = idRef;
    public override string ToString() => $"->#{IdRef}";
}

public sealed class NrbfNull : NrbfRecord
{
    public static NrbfNull Instance { get; } = new();
    public override RecordType RecordType => RecordType.ObjectNull;
}

public sealed class NrbfNullMultiple(int count, bool short256) : NrbfRecord
{
    public override RecordType RecordType => Short256 ? RecordType.ObjectNullMultiple256 : RecordType.ObjectNullMultiple;
    public int Count { get; } = count;
    /// <summary>True for ObjectNullMultiple256 (one-byte count).</summary>
    public bool Short256 { get; } = short256;
}

public sealed record NrbfHeader(int RootId, int HeaderId = -1, int MajorVersion = 1, int MinorVersion = 0);

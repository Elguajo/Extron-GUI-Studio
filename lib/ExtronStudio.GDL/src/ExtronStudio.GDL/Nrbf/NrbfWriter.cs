using System.Buffers.Binary;
using System.Text;
using ExtronStudio.Gdl.Diagnostics;

namespace ExtronStudio.Gdl.Nrbf;

/// <summary>
/// Writes an <see cref="NrbfDocument"/> as MS-NRBF. Before writing, the graph is checked for unique ids,
/// metadata defined before use, resolvable references and libraries, value/member agreement and array lengths.
/// Object ids must also be unique in absolute value: GUI Designer 1.28.0.7 refuses a project in which an object
/// has id n and an inline value type has id -n (E-018, E-021). BinaryFormatter never writes such pairs, because
/// it numbers both kinds from one counter.
/// </summary>
public sealed class NrbfWriter
{
    static readonly UTF8Encoding Utf8 = new(false, true);

    readonly MemoryStream output = new();
    readonly HashSet<int> objectIds = [];
    readonly HashSet<long> objectMagnitudes = [];
    readonly HashSet<int> libraryIds = [];
    readonly Dictionary<int, ClassMetadata> metadata = [];
    readonly List<int> references = [];
    readonly List<int> libraryUses = [];

    public static byte[] Write(NrbfDocument document)
    {
        var w = new NrbfWriter();
        w.WriteDocument(document);
        return w.output.ToArray();
    }

    void WriteDocument(NrbfDocument doc)
    {
        U8((byte)RecordType.SerializedStreamHeader);
        I32(doc.Header.RootId); I32(doc.Header.HeaderId); I32(doc.Header.MajorVersion); I32(doc.Header.MinorVersion);
        foreach (var r in doc.Records) Record(r, topLevel: true);
        U8((byte)RecordType.MessageEnd);
        foreach (var id in references)
            if (!objectIds.Contains(id)) throw new GdlFormatException($"reference to missing object {id}");
        foreach (var id in libraryUses)
            if (!libraryIds.Contains(id)) throw new GdlFormatException($"reference to missing library {id}");
        if (!objectIds.Contains(doc.Header.RootId)) throw new GdlFormatException($"root object {doc.Header.RootId} is missing");
    }

    void Record(NrbfRecord r, bool topLevel = false)
    {
        if (r.PrecedingLibraries is { } libs)
        {
            if (topLevel) throw new GdlFormatException("PrecedingLibraries are only valid inside classes and arrays");
            foreach (var l in libs) Record(l, topLevel: true);
        }
        switch (r)
        {
            case NrbfLibrary l:
                if (!libraryIds.Add(l.Id)) throw new GdlFormatException($"duplicate library id {l.Id}");
                U8((byte)RecordType.BinaryLibrary); I32(l.Id); Text(l.Name);
                break;
            case NrbfString s:
                Id(s.Id);
                U8((byte)RecordType.BinaryObjectString); I32(s.Id); Text(s.Value);
                break;
            case NrbfReference m:
                references.Add(m.IdRef);
                U8((byte)RecordType.MemberReference); I32(m.IdRef);
                break;
            case NrbfNull:
                U8((byte)RecordType.ObjectNull);
                break;
            case NrbfNullMultiple n:
                if (n.Short256)
                {
                    if (n.Count is < 1 or > 255) throw new GdlFormatException("ObjectNullMultiple256 count out of range");
                    U8((byte)RecordType.ObjectNullMultiple256); U8((byte)n.Count);
                }
                else { U8((byte)RecordType.ObjectNullMultiple); I32(n.Count); }
                break;
            case NrbfPrimitiveTyped t:
                U8((byte)RecordType.MemberPrimitiveTyped); U8((byte)t.Value.Type); Primitive(t.Value.Type, t.Value.Value);
                break;
            case NrbfClass c:
                Class(c);
                break;
            case NrbfArray a:
                Array(a);
                break;
            default:
                throw new GdlFormatException($"cannot write {r.GetType().Name}");
        }
    }

    void Class(NrbfClass c)
    {
        Id(c.Id);
        var meta = c.Metadata;
        if (c.Values.Length != meta.MemberNames.Count)
            throw new GdlFormatException($"{meta.Name}#{c.Id}: {c.Values.Length} values for {meta.MemberNames.Count} members");
        U8((byte)c.Kind);
        I32(c.Id);
        if (c.Kind == RecordType.ClassWithId)
        {
            if (!metadata.TryGetValue(c.MetadataId, out var defined) || !ReferenceEquals(defined, meta))
                throw new GdlFormatException($"{meta.Name}#{c.Id}: metadata {c.MetadataId} is not defined earlier in the stream");
            I32(c.MetadataId);
        }
        else
        {
            bool typed = c.Kind is RecordType.ClassWithMembersAndTypes or RecordType.SystemClassWithMembersAndTypes;
            bool hasLibrary = c.Kind is RecordType.ClassWithMembersAndTypes or RecordType.ClassWithMembers;
            if (typed != meta.MemberTypes is not null || hasLibrary != meta.LibraryId is not null)
                throw new GdlFormatException($"{meta.Name}#{c.Id}: metadata does not match record type {c.Kind}");
            if (c.MetadataId != c.Id) throw new GdlFormatException($"{meta.Name}#{c.Id}: defining record must use its own id as MetadataId");
            metadata[c.Id] = meta;
            Text(meta.Name);
            I32(meta.MemberNames.Count);
            foreach (var n in meta.MemberNames) Text(n);
            if (meta.MemberTypes is { } types)
            {
                foreach (var t in types) U8((byte)t.Kind);
                foreach (var t in types) AdditionalInfo(t);
            }
            if (meta.LibraryId is { } lib) { libraryUses.Add(lib); I32(lib); }
        }
        for (int i = 0; i < c.Values.Length; i++)
        {
            var v = c.Values[i] ?? throw new GdlFormatException($"{meta.Name}#{c.Id}: member {meta.MemberNames[i]} has no value");
            if (meta.MemberTypes is { } types && types[i].Kind == BinaryType.Primitive)
            {
                if (v is not NrbfPrimitive p || p.Type != types[i].Primitive)
                    throw new GdlFormatException($"{meta.Name}#{c.Id}.{meta.MemberNames[i]}: expected inline {types[i].Primitive}");
                Primitive(p.Type, p.Value);
            }
            else
            {
                if (v is not NrbfRecord r || r is NrbfNullMultiple)
                    throw new GdlFormatException($"{meta.Name}#{c.Id}.{meta.MemberNames[i]}: expected a record");
                Record(r);
            }
        }
    }

    void Array(NrbfArray a)
    {
        Id(a.Id);
        long total = a.TotalLength;
        switch (a.Kind)
        {
            case RecordType.ArraySinglePrimitive:
                if (a.ElementType.Kind != BinaryType.Primitive) throw new GdlFormatException($"array #{a.Id}: element type must be primitive");
                U8((byte)a.Kind); I32(a.Id); I32(a.Lengths.Single()); U8((byte)a.ElementType.Primitive);
                break;
            case RecordType.ArraySingleObject:
            case RecordType.ArraySingleString:
                U8((byte)a.Kind); I32(a.Id); I32(a.Lengths.Single());
                break;
            case RecordType.BinaryArray:
                U8((byte)a.Kind); I32(a.Id); U8((byte)a.ArrayType); I32(a.Lengths.Length);
                foreach (var n in a.Lengths) I32(n);
                bool offset = a.ArrayType is BinaryArrayType.SingleOffset or BinaryArrayType.JaggedOffset or BinaryArrayType.RectangularOffset;
                if (offset != a.LowerBounds is not null || (a.LowerBounds is { } lb && lb.Length != a.Lengths.Length))
                    throw new GdlFormatException($"array #{a.Id}: lower bounds do not match the array type");
                if (a.LowerBounds is { } bounds) foreach (var n in bounds) I32(n);
                U8((byte)a.ElementType.Kind);
                AdditionalInfo(a.ElementType);
                break;
            default:
                throw new GdlFormatException($"array #{a.Id}: invalid record type {a.Kind}");
        }
        if (a.ElementType.Kind == BinaryType.Primitive)
        {
            var raw = a.PrimitiveData ?? throw new GdlFormatException($"array #{a.Id}: primitive data missing");
            int size = NrbfReader.Size(a.ElementType.Primitive);
            if (size > 0 && raw.Length != total * size)
                throw new GdlFormatException($"array #{a.Id}: {raw.Length} bytes for {total} elements");
            output.Write(raw);
        }
        else
        {
            var items = a.Items ?? throw new GdlFormatException($"array #{a.Id}: items missing");
            long count = 0;
            foreach (var item in items)
            {
                count += item is NrbfNullMultiple m ? m.Count : 1;
                Record(item);
            }
            if (count != total) throw new GdlFormatException($"array #{a.Id}: {count} elements for length {total}");
        }
    }

    void AdditionalInfo(MemberType t)
    {
        switch (t.Kind)
        {
            case BinaryType.Primitive:
            case BinaryType.PrimitiveArray:
                U8((byte)t.Primitive);
                break;
            case BinaryType.SystemClass:
                Text(t.ClassName ?? throw new GdlFormatException("SystemClass member without class name"));
                break;
            case BinaryType.Class:
                Text(t.ClassName ?? throw new GdlFormatException("Class member without class name"));
                libraryUses.Add(t.LibraryId);
                I32(t.LibraryId);
                break;
        }
    }

    void Primitive(PrimitiveType type, object value)
    {
        Span<byte> b = stackalloc byte[8];
        switch (type, value)
        {
            case (PrimitiveType.Boolean, bool v): U8(v ? (byte)1 : (byte)0); break;
            case (PrimitiveType.Byte, byte v): U8(v); break;
            case (PrimitiveType.SByte, sbyte v): U8((byte)v); break;
            case (PrimitiveType.Char, string v):
                if (v.Length is < 1 or > 2) throw new GdlFormatException("Char must be one character");
                output.Write(Utf8.GetBytes(v));
                break;
            case (PrimitiveType.Decimal, string v): Text(v); break;
            case (PrimitiveType.Double, double v): BinaryPrimitives.WriteDoubleLittleEndian(b, v); output.Write(b[..8]); break;
            case (PrimitiveType.Single, float v): BinaryPrimitives.WriteSingleLittleEndian(b, v); output.Write(b[..4]); break;
            case (PrimitiveType.Int16, short v): BinaryPrimitives.WriteInt16LittleEndian(b, v); output.Write(b[..2]); break;
            case (PrimitiveType.UInt16, ushort v): BinaryPrimitives.WriteUInt16LittleEndian(b, v); output.Write(b[..2]); break;
            case (PrimitiveType.Int32, int v): I32(v); break;
            case (PrimitiveType.UInt32, uint v): BinaryPrimitives.WriteUInt32LittleEndian(b, v); output.Write(b[..4]); break;
            case (PrimitiveType.Int64 or PrimitiveType.TimeSpan, long v): BinaryPrimitives.WriteInt64LittleEndian(b, v); output.Write(b[..8]); break;
            case (PrimitiveType.UInt64 or PrimitiveType.DateTime, ulong v): BinaryPrimitives.WriteUInt64LittleEndian(b, v); output.Write(b[..8]); break;
            default:
                throw new GdlFormatException($"value {value} ({value?.GetType().Name}) does not match primitive type {type}");
        }
    }

    void Id(int id)
    {
        if (!objectIds.Add(id)) throw new GdlFormatException($"duplicate object id {id}");
        if (!objectMagnitudes.Add(Math.Abs((long)id)))
            throw new GdlFormatException($"object ids {id} and {-(long)id} both exist; GUI Designer refuses such a project");
    }

    void Text(string s)
    {
        var bytes = Utf8.GetBytes(s);
        uint n = (uint)bytes.Length;
        while (n >= 0x80) { U8((byte)(n | 0x80)); n >>= 7; }
        U8((byte)n);
        output.Write(bytes);
    }

    void U8(byte b) => output.WriteByte(b);

    void I32(int v)
    {
        Span<byte> b = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(b, v);
        output.Write(b);
    }
}

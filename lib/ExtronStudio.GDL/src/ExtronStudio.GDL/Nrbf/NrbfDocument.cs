using ExtronStudio.Gdl.Diagnostics;

namespace ExtronStudio.Gdl.Nrbf;

/// <summary>
/// A complete NRBF stream as records in stream order. Reading and writing it back without changes
/// reproduces the input byte for byte. No CLR objects are created from the stream.
/// </summary>
public sealed class NrbfDocument
{
    public required NrbfHeader Header { get; set; }

    /// <summary>Top-level records in stream order, without the header and MessageEnd.</summary>
    public List<NrbfRecord> Records { get; } = [];

    Dictionary<int, NrbfObject>? objects;
    Dictionary<int, NrbfLibrary>? libraries;

    /// <summary>Every object with an id (classes, strings, arrays), including ones nested inline.</summary>
    public IReadOnlyDictionary<int, NrbfObject> Objects => objects ??= Index().Objects;
    public IReadOnlyDictionary<int, NrbfLibrary> Libraries => libraries ??= Index().Libraries;

    public NrbfClass Root => Objects.TryGetValue(Header.RootId, out var r) && r is NrbfClass c
        ? c : throw new GdlFormatException($"root object {Header.RootId} is missing or not a class");

    /// <summary>Call after structural edits (adding or removing records) so lookups see them.</summary>
    public void Reindex() { objects = null; libraries = null; }

    /// <summary>Follows a MemberReference; other values are returned unchanged.</summary>
    public NrbfValue Resolve(NrbfValue value) => value is NrbfReference r
        ? Objects.TryGetValue(r.IdRef, out var o) ? o : throw new GdlFormatException($"dangling reference to {r.IdRef}")
        : value;

    public NrbfClass? Class(NrbfValue value) => Resolve(value) as NrbfClass;
    public NrbfArray? Array(NrbfValue value) => Resolve(value) as NrbfArray;
    public string? String(NrbfValue value) => Resolve(value) switch
    {
        NrbfString s => s.Value,
        NrbfNull => null,
        var v => throw new GdlFormatException($"expected a string, found {v}"),
    };

    public IEnumerable<NrbfClass> Classes(string? shortName = null) =>
        Objects.Values.OfType<NrbfClass>().Where(c => shortName is null || c.Metadata.ShortName == shortName);

    /// <summary>Visits every record reachable from the top-level list, depth first, in stream order.</summary>
    public IEnumerable<NrbfRecord> Walk()
    {
        var stack = new Stack<NrbfRecord>();
        for (int i = Records.Count - 1; i >= 0; i--) stack.Push(Records[i]);
        while (stack.Count > 0)
        {
            var r = stack.Pop();
            if (r.PrecedingLibraries is { } libs)
                foreach (var l in libs) yield return l;
            yield return r;
            IEnumerable<NrbfRecord> children = r switch
            {
                NrbfClass c => c.Values.OfType<NrbfRecord>(),
                NrbfArray { Items: { } items } => items,
                _ => [],
            };
            foreach (var child in children.Reverse()) stack.Push(child);
        }
    }

    (Dictionary<int, NrbfObject> Objects, Dictionary<int, NrbfLibrary> Libraries) Index()
    {
        var objs = new Dictionary<int, NrbfObject>();
        var libs = new Dictionary<int, NrbfLibrary>();
        foreach (var r in Walk())
        {
            if (r is NrbfLibrary l) { if (!libs.TryAdd(l.Id, l)) throw new GdlFormatException($"duplicate library id {l.Id}"); }
            else if (r is NrbfObject o && !objs.TryAdd(o.Id, o)) throw new GdlFormatException($"duplicate object id {o.Id}");
        }
        objects = objs;
        libraries = libs;
        return (objs, libs);
    }
}

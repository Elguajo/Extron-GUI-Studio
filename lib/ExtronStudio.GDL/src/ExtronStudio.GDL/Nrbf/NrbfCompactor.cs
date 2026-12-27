using ExtronStudio.Gdl.Diagnostics;

namespace ExtronStudio.Gdl.Nrbf;

/// <summary>
/// Removes records that cannot be reached from the root, keeping the stream valid:
/// an object still referenced but written inside a removed record moves to the top level,
/// the first remaining user of a removed class definition becomes the new definition,
/// and libraries written only before removed records are kept at the start.
/// </summary>
public static class NrbfCompactor
{
    /// <summary>Returns the number of objects removed.</summary>
    public static int RemoveUnreachable(NrbfDocument doc)
    {
        doc.Reindex();
        var objects = doc.Objects;
        var reachable = new HashSet<NrbfRecord>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<NrbfRecord>();
        stack.Push(doc.Root);
        while (stack.Count > 0)
        {
            var r = stack.Pop();
            if (r is NrbfReference m)
            {
                if (!objects.TryGetValue(m.IdRef, out var target)) throw new GdlFormatException($"dangling reference to {m.IdRef}");
                r = target;
            }
            if (!reachable.Add(r)) continue;
            foreach (var child in Children(r)) stack.Push(child);
        }

        // Objects written inside an unreachable record but reachable through a reference move to the top level.
        var moved = new List<NrbfRecord>();
        foreach (var top in doc.Records.Where(t => !reachable.Contains(t) && t is not NrbfLibrary))
            Collect(top, reachable, moved);

        int before = objects.Count;
        var libraries = doc.Libraries.Values.ToList();
        doc.Records.RemoveAll(t => t is not NrbfLibrary && !reachable.Contains(t));
        foreach (var o in moved)
        {
            if (o.PrecedingLibraries is { } libs) { doc.Records.AddRange(libs); o.PrecedingLibraries = null; }
            doc.Records.Add(o);
        }
        doc.Reindex();
        var missing = libraries.Where(l => !doc.Libraries.ContainsKey(l.Id)).ToList();
        foreach (var l in missing) l.PrecedingLibraries = null;
        doc.Records.InsertRange(0, missing);

        // Re-establish class definitions in stream order.
        var defined = new Dictionary<int, int>();
        foreach (var c in doc.Walk().OfType<NrbfClass>())
        {
            if (c.Kind != RecordType.ClassWithId) { defined[c.Id] = c.Id; continue; }
            if (defined.TryGetValue(c.MetadataId, out var definition)) { c.MetadataId = definition; continue; }
            defined[c.MetadataId] = c.Id;
            c.Kind = c.Metadata.LibraryId is not null ? RecordType.ClassWithMembersAndTypes : RecordType.SystemClassWithMembersAndTypes;
            c.MetadataId = c.Id;
        }
        doc.Reindex();
        return before - doc.Objects.Count;
    }

    /// <summary>Topmost reachable objects inside an unreachable record, detached from it.</summary>
    static void Collect(NrbfRecord host, HashSet<NrbfRecord> reachable, List<NrbfRecord> moved)
    {
        switch (host)
        {
            case NrbfClass c:
                for (int i = 0; i < c.Values.Length; i++)
                {
                    if (c.Values[i] is not NrbfRecord child) continue;
                    if (reachable.Contains(child) && child is not NrbfReference) { moved.Add(child); c.Values[i] = NrbfNull.Instance; }
                    else Collect(child, reachable, moved);
                }
                break;
            case NrbfArray { Items: { } items }:
                for (int i = 0; i < items.Count; i++)
                {
                    if (reachable.Contains(items[i]) && items[i] is not NrbfReference) { moved.Add(items[i]); items[i] = NrbfNull.Instance; }
                    else Collect(items[i], reachable, moved);
                }
                break;
        }
    }

    static IEnumerable<NrbfRecord> Children(NrbfRecord r) => r switch
    {
        NrbfClass c => c.Values.OfType<NrbfRecord>(),
        NrbfArray { Items: { } items } => items,
        _ => [],
    };
}

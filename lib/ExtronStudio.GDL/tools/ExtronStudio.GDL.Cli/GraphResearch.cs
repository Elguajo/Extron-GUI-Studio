using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Nrbf;

/// <summary>
/// Phase 3 research (01-004, E-018…E-020): how the NRBF graph is laid out, and copies with one structural
/// parameter changed. Not part of the library API.
/// </summary>
static class GraphResearch
{
    public const string Variants = "ids-dense | ids-dense-no-mirror | ids-mirror-one | ids-mirror-class | ids-gaps | ids-reverse | meta-repeat | share-string | share-color";

    /// <summary>Record ids in stream order, metadata definitions and shared references.</summary>
    public static void Stats(string path)
    {
        var doc = GdlFile.Open(path).Project;
        var objects = doc.Walk().OfType<NrbfObject>().Where(o => o is not NrbfLibrary).ToList();
        var ids = objects.Select(o => o.Id).ToList();
        var positive = ids.Where(i => i > 0).ToList();
        var libs = doc.Libraries.Keys.OrderBy(i => i).ToList();
        Console.WriteLine(path);
        Console.WriteLine($"  objects    {ids.Count} with ids, {positive.Count} positive, {ids.Count - positive.Count} negative (inline value types)");
        Console.WriteLine($"  libraries  {string.Join(", ", libs)}; library ids shared with objects: {libs.Count(positive.Contains)}");
        Console.WriteLine($"  first ids  {string.Join(" ", ids.Take(24))}");
        Console.WriteLine($"  positive   min {positive.Min()} max {positive.Max()}, increasing in stream order: {Increasing(positive)}, " +
                          $"holes in 1..max: {positive.Max() - positive.Count - libs.Count(l => l <= positive.Max())}");
        var top = doc.Records.OfType<NrbfObject>().Select(o => o.Id).ToList();
        Console.WriteLine($"  top-level  {doc.Records.Count} records, root #{doc.Header.RootId} at index {doc.Records.IndexOf(doc.Root)}, " +
                          $"top-level ids increasing: {Increasing(top.Where(i => i > 0).ToList())}");

        var classes = doc.Walk().OfType<NrbfClass>().ToList();
        var full = classes.Where(c => c.Kind != RecordType.ClassWithId).ToList();
        var repeated = full.GroupBy(c => c.Metadata.Name).Where(g => g.Count() > 1).ToList();
        Console.WriteLine($"  metadata   {classes.Count} classes: {full.Count} with members, {classes.Count - full.Count} ClassWithId; " +
                          $"definitions repeated for {repeated.Count} classes" +
                          (repeated.Count > 0 ? $" ({string.Join(", ", repeated.Take(5).Select(g => $"{Short(g.Key)}×{g.Count()}"))})" : ""));
        var byMeta = classes.Where(c => c.Kind == RecordType.ClassWithId).GroupBy(c => c.MetadataId)
            .Count(g => g.Any(c => !ReferenceEquals(c.Metadata, doc.Objects[g.Key] is NrbfClass d ? d.Metadata : null)));
        Console.WriteLine($"  ClassWithId pointing to a definition of another shape: {byMeta}");

        var refs = doc.Walk().OfType<NrbfReference>().GroupBy(r => r.IdRef).ToDictionary(g => g.Key, g => g.Count());
        var strings = objects.OfType<NrbfString>().ToList();
        var sharedStrings = strings.Where(s => refs.ContainsKey(s.Id)).ToList();
        Console.WriteLine($"  strings    {strings.Count}, shared (inline + MemberReference) {sharedStrings.Count}: " +
                          string.Join(", ", sharedStrings.Take(8).Select(s => $"\"{Trim(s.Value)}\"×{refs[s.Id] + 1}")));
        var sharedClasses = objects.OfType<NrbfClass>().Where(c => refs.GetValueOrDefault(c.Id) > 1)
            .GroupBy(c => c.Metadata.ShortName).Select(g => $"{g.Key}×{g.Count()}").ToList();
        Console.WriteLine($"  classes referenced more than once: {(sharedClasses.Count == 0 ? "none" : string.Join(", ", sharedClasses))}");
        var colors = objects.OfType<NrbfClass>().Where(c => c.Metadata.ShortName == "PBColor").ToList();
        Console.WriteLine($"  PBColor    {colors.Count} records ({colors.Count(c => c.Id < 0)} inline), referenced: {colors.Count(c => refs.ContainsKey(c.Id))}");
    }

    public static int Transform(string input, string output, string variant)
    {
        var gdl = GdlFile.Open(input);
        var doc = gdl.Project;
        string note = variant switch
        {
            "ids-dense" => Renumber(doc, Dense(doc, avoidMirrors: false)),
            "ids-dense-no-mirror" => Renumber(doc, Dense(doc, avoidMirrors: true)),
            "ids-mirror-one" => MirrorOne(doc, color: false),
            "ids-mirror-class" => MirrorOne(doc, color: true),
            "ids-gaps" => Renumber(doc, ids => ids.Select((_, i) => 1000 + 37 * i).ToList()),
            "ids-reverse" => Renumber(doc, ids => ids.Select((_, i) => 100000 - i).ToList()),
            "meta-repeat" => RepeatMetadata(doc),
            "share-string" => ShareString(doc),
            "share-color" => ShareColor(doc),
            _ => throw new ArgumentException($"unknown variant {variant}; expected {Variants}"),
        };
        doc.Reindex();
        gdl.DropBuild();
        gdl.Save(output);
        var bytes = File.ReadAllBytes(output);
        Console.WriteLine($"{output}  {bytes.Length} bytes  sha256 {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))}");
        Console.WriteLine($"  {variant}: {note}");
        return 0;
    }

    /// <summary>1, 2, 3, … in stream order, skipping library ids (as BinaryFormatter, which numbers both from one counter).</summary>
    static Func<List<int>, List<int>> Dense(NrbfDocument doc, bool avoidMirrors) => ids =>
    {
        var libs = doc.Libraries.Keys.ToHashSet();
        if (avoidMirrors) libs.UnionWith(doc.Walk().OfType<NrbfObject>().Where(o => o.Id < 0).Select(o => -o.Id));
        var result = new List<int>();
        int next = 0;
        foreach (var _ in ids)
        {
            do next++; while (libs.Contains(next));
            result.Add(next);
        }
        return result;
    };

    /// <summary>
    /// Gives positive object ids new values in stream order; inline value types keep their negative ids.
    /// References, ClassWithId metadata ids and the header root id follow.
    /// </summary>
    static string Renumber(NrbfDocument doc, Func<List<int>, List<int>> scheme)
    {
        var objects = doc.Walk().OfType<NrbfObject>().Where(o => o is not NrbfLibrary && o.Id > 0).ToList();
        var fresh = scheme(objects.Select(o => o.Id).ToList());
        var map = new Dictionary<int, int>();
        for (int i = 0; i < objects.Count; i++) map[objects[i].Id] = fresh[i];
        foreach (var r in doc.Walk())
        {
            switch (r)
            {
                case NrbfReference m: m.IdRef = map[m.IdRef]; break;
                case NrbfClass c:
                    if (c.MetadataId > 0) c.MetadataId = map[c.MetadataId];
                    if (c.Id > 0) c.Id = map[c.Id];
                    break;
                case NrbfObject o when o is not NrbfLibrary && o.Id > 0: o.Id = map[o.Id]; break;
            }
        }
        doc.Header = doc.Header with { RootId = map[doc.Header.RootId] };
        return $"{objects.Count} ids, first {string.Join(" ", fresh.Take(6))}, root {doc.Header.RootId}";
    }

    /// <summary>
    /// One positive object (the Title text string) gets the absolute value of an inline value type's negative id,
    /// so that n and -n both exist. All other ids stay as they are.
    /// </summary>
    static string MirrorOne(NrbfDocument doc, bool color)
    {
        var title = Control(doc, "Title");
        var text = doc.Resolve(title[color ? "PBControl+textColorField" : "PBControl+textField"]) as NrbfObject
            ?? throw new ArgumentException("Title has no text or color");
        var used = doc.Walk().OfType<NrbfObject>().Select(o => o.Id).ToHashSet();
        int mirror = doc.Walk().OfType<NrbfObject>().Where(o => o.Id < 0).Select(o => -o.Id).First(i => !used.Contains(i));
        int old = text.Id;
        text.Id = mirror;
        if (text is NrbfClass c && c.MetadataId == old) c.MetadataId = mirror;
        foreach (var x in doc.Walk().OfType<NrbfClass>().Where(x => x.MetadataId == old)) x.MetadataId = mirror;
        foreach (var r in doc.Walk().OfType<NrbfReference>().Where(r => r.IdRef == old)) r.IdRef = mirror;
        return $"Title {(color ? "text color " + text : "text string")} #{old} -> #{mirror} (inline value #-{mirror} exists)";
    }

    /// <summary>Every ClassWithId becomes a full ClassWithMembersAndTypes record repeating its metadata.</summary>
    static string RepeatMetadata(NrbfDocument doc)
    {
        int n = 0;
        foreach (var c in doc.Walk().OfType<NrbfClass>().Where(c => c.Kind == RecordType.ClassWithId).ToList())
        {
            c.Kind = c.Metadata.LibraryId is not null ? RecordType.ClassWithMembersAndTypes : RecordType.SystemClassWithMembersAndTypes;
            c.MetadataId = c.Id;
            n++;
        }
        return $"{n} ClassWithId records written with full metadata";
    }

    /// <summary>The Mute Normal state's font name becomes a reference to the Title font name string (both "Arial").</summary>
    static string ShareString(NrbfDocument doc)
    {
        var titleFont = doc.Class(Control(doc, "Title")["PBControl+fontField"]) ?? throw new ArgumentException("Title has no font");
        var stateFont = doc.Class(NormalState(doc)["fontField"]) ?? throw new ArgumentException("Mute Normal has no font");
        if (doc.Resolve(titleFont["nameField"]) is not NrbfString s || doc.Resolve(stateFont["nameField"]) is not NrbfString old || s.Value != old.Value)
            throw new ArgumentException("font names differ");
        stateFont["nameField"] = new NrbfReference(s.Id);
        return $"Mute Normal PBFont#{stateFont.Id}.nameField -> string #{s.Id} \"{s.Value}\" of Title PBFont#{titleFont.Id} (own string #{old.Id} dropped)";
    }

    /// <summary>The Mute Normal state's text color becomes a reference to the Title text color object (both 247, 250, 255).</summary>
    static string ShareColor(NrbfDocument doc)
    {
        var title = Control(doc, "Title");
        var state = NormalState(doc);
        var color = doc.Class(title["PBControl+textColorField"]) ?? throw new ArgumentException("Title has no text color");
        var old = doc.Class(state["textColorField"]) ?? throw new ArgumentException("Mute Normal has no text color");
        if (!Same(doc, color["valueField"], old["valueField"])) throw new ArgumentException("text colors differ");
        state["textColorField"] = new NrbfReference(color.Id);
        if (!doc.Walk().OfType<NrbfReference>().Any(r => r.IdRef == old.Id)) doc.Records.Remove(old);
        return $"Mute Normal PBState#{state.Id}.textColorField -> PBColor #{color.Id} of Title; PBColor #{old.Id} {(doc.Records.Contains(old) ? "kept" : "removed")}";
    }

    static NrbfClass NormalState(NrbfDocument doc)
    {
        var states = doc.Class(Control(doc, "Mute")["PBControlBase+statesField"]) ?? throw new ArgumentException("Mute has no states");
        var list = doc.Class(states["mItems"]) ?? throw new ArgumentException("Mute has no state list");
        var items = doc.Array(list["_items"])?.Items ?? throw new ArgumentException("Mute state list has no items");
        return doc.Class(items[0]) ?? throw new ArgumentException("Mute has no Normal state");
    }

    static bool Same(NrbfDocument doc, NrbfValue a, NrbfValue b) => (doc.Resolve(a), doc.Resolve(b)) switch
    {
        (NrbfPrimitive x, NrbfPrimitive y) => Equals(x.Value, y.Value),
        (NrbfString x, NrbfString y) => x.Value == y.Value,
        (NrbfNull, NrbfNull) => true,
        (NrbfClass x, NrbfClass y) => x.Metadata.Name == y.Metadata.Name && x.Values.Zip(y.Values).All(p => Same(doc, p.First, p.Second)),
        _ => false,
    };

    static NrbfClass Control(NrbfDocument doc, string name) =>
        doc.Classes().FirstOrDefault(c => c.Has("PBControlBase+nameField") && doc.Resolve(c["PBControlBase+nameField"]) is NrbfString s && s.Value == name)
        ?? throw new ArgumentException($"control {name} not found");

    static bool Increasing(List<int> ids) => ids.Zip(ids.Skip(1)).All(p => p.First < p.Second);
    static string Short(string name) => name[(name.LastIndexOf('.') + 1)..];
    static string Trim(string s) => s.Length <= 24 ? s : s[..21] + "...";
}

using System.Globalization;
using ExtronStudio.Gdl;
using ExtronStudio.Gdl.Nrbf;

/// <summary>
/// Phase 5 (OBJECT_MODEL.ru.md): which control classes a project holds and what values each member takes.
/// Values are summarised, never written out as data: primitives and strings show up to a few distinct values,
/// objects show their class, enums their numbers.
/// </summary>
static class ObjectResearch
{
    const int MaxDistinct = 6;

    /// <summary>Instances per class, and for each class name given, every member with its distinct values.</summary>
    public static int Classes(string[] args)
    {
        var files = args.TakeWhile(a => a != "--class").ToList();
        var wanted = args.SkipWhile(a => a != "--class").Skip(1).ToList();
        var docs = files.Select(f => (File: f, Doc: GdlFile.Open(f).Project)).ToList();
        if (wanted.Count == 0)
        {
            foreach (var (file, doc) in docs)
            {
                Console.WriteLine(file);
                foreach (var g in doc.Classes().GroupBy(c => c.Metadata.ShortName).OrderBy(g => g.Key, StringComparer.Ordinal))
                    if (g.Key.StartsWith("PB", StringComparison.Ordinal))
                        Console.WriteLine($"  {g.Key,-34} {g.Count(),5}  members {g.First().Metadata.MemberNames.Count}");
            }
            return 0;
        }
        foreach (var name in wanted)
        {
            var instances = docs.SelectMany(d => d.Doc.Classes().Where(c => c.Metadata.ShortName == name).Select(c => (d.Doc, Class: c))).ToList();
            Console.WriteLine($"{name}: {instances.Count} instance(s) in {docs.Count} file(s)");
            if (instances.Count == 0) continue;
            var meta = instances[0].Class.Metadata;
            for (int i = 0; i < meta.MemberNames.Count; i++)
            {
                var values = instances.Select(x => Summary(x.Doc, x.Class.Values[i])).GroupBy(v => v)
                    .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
                var shown = string.Join(" | ", values.Take(MaxDistinct).Select(g => values.Count == 1 ? g.Key : $"{g.Key} ×{g.Count()}"));
                if (values.Count > MaxDistinct) shown += $" | … {values.Count} distinct";
                Console.WriteLine($"  {meta.MemberNames[i],-52} {(meta.MemberTypes is { } types ? Type(types[i]) : ""),-26} {shown}");
            }
            Duplicates(instances);
        }
        return 0;
    }

    /// <summary>
    /// Every member of one named object (page, popup or control) as "path = value" lines, nested objects included,
    /// for diffing a generated object against one GUI Designer wrote. Other named objects (child controls) are not
    /// entered: they show as their class and name.
    /// </summary>
    public static int Dump(string[] a)
    {
        var doc = GdlFile.Open(a[0]).Project;
        var target = doc.Classes().FirstOrDefault(c => c.Has("PBControlBase+nameField") && doc.String(c["PBControlBase+nameField"]) == a[1])
            ?? throw new ArgumentException($"object {a[1]} not found");
        var seen = new HashSet<NrbfObject>();
        void Walk(string path, NrbfValue value, bool root)
        {
            var v = doc.Resolve(value);
            switch (v)
            {
                case NrbfClass c when !root && c.Has("PBControlBase+nameField"):
                    Console.WriteLine($"{path} = {c.Metadata.ShortName} \"{doc.String(c["PBControlBase+nameField"])}\"");
                    return;
                case NrbfClass c when root || !IsLeaf(c):
                    if (!seen.Add(c)) { Console.WriteLine($"{path} = (seen {c.Metadata.ShortName})"); return; }
                    if (!root) Console.WriteLine($"{path} : {c.Metadata.ShortName}");
                    for (int i = 0; i < c.Values.Length; i++)
                        Walk(root ? c.Metadata.MemberNames[i] : $"{path}.{c.Metadata.MemberNames[i]}", c.Values[i], false);
                    return;
                case NrbfArray arr when arr.Items is { } items:
                    Console.WriteLine($"{path} = {Summary(doc, arr)}");
                    for (int i = 0; i < items.Count; i++) Walk($"{path}[{i}]", items[i], false);
                    return;
                default:
                    Console.WriteLine($"{path} = {Summary(doc, v)}");
                    return;
            }
        }
        Walk(a[1], target, true);
        return 0;
    }

    static bool IsLeaf(NrbfClass c) =>
        (c.Has("value__") && c.Values.Length == 1) || c.Metadata.ShortName == "PBColor"
        || c.Metadata.ShortName.StartsWith("PBResourceReference", StringComparison.Ordinal);

    /// <summary>
    /// Research copy with members of one named control set to new values: pairs "member=value" (primitive members,
    /// the value keeps the member's primitive type). Drops the build entry.
    /// </summary>
    public static int SetControl(string[] a)
    {
        var gdl = GdlFile.Open(a[0]);
        var doc = gdl.Project;
        var control = doc.Classes().FirstOrDefault(c => c.Has("PBControlBase+nameField") && doc.String(c["PBControlBase+nameField"]) == a[2])
            ?? throw new ArgumentException($"control {a[2]} not found");
        foreach (var pair in a.Skip(3))
        {
            int eq = pair.IndexOf('=');
            if (eq <= 0) throw new ArgumentException($"expected member=value: {pair}");
            string member = pair[..eq], text = pair[(eq + 1)..];
            if (control[member] is not NrbfPrimitive old) throw new ArgumentException($"{member} is not a primitive member");
            object value = old.Type switch
            {
                PrimitiveType.Int32 => int.Parse(text, CultureInfo.InvariantCulture),
                PrimitiveType.UInt16 => ushort.Parse(text, CultureInfo.InvariantCulture),
                PrimitiveType.UInt64 => ulong.Parse(text, CultureInfo.InvariantCulture),
                PrimitiveType.Int64 => long.Parse(text, CultureInfo.InvariantCulture),
                PrimitiveType.Boolean => bool.Parse(text),
                PrimitiveType.Single => float.Parse(text, CultureInfo.InvariantCulture),
                PrimitiveType.Double => double.Parse(text, CultureInfo.InvariantCulture),
                _ => throw new ArgumentException($"{member}: type {old.Type} is not supported"),
            };
            Console.WriteLine($"  {a[2]}.{member}: {old.Value} -> {value}");
            control[member] = new NrbfPrimitive(old.Type, value);
        }
        gdl.DropBuild();
        gdl.Save(a[1]);
        var bytes = File.ReadAllBytes(a[1]);
        Console.WriteLine($"{a[1]}  {bytes.Length} bytes  sha256 {Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))}");
        return 0;
    }

    /// <summary>
    /// Members repeated under several declaring classes (leftField, PBControl+leftField, PBControlBase+leftField,
    /// PBDrawObject+leftField…): how many instances hold different values in the copies.
    /// </summary>
    static void Duplicates(List<(NrbfDocument Doc, NrbfClass Class)> instances)
    {
        var names = instances[0].Class.Metadata.MemberNames;
        var groups = names.Select((n, i) => (Base: n[(n.LastIndexOf('+') + 1)..], Index: i))
            .GroupBy(x => x.Base).Where(g => g.Count() > 1).ToList();
        if (groups.Count == 0) return;
        Console.WriteLine("  duplicated members (copies under several declaring classes):");
        foreach (var g in groups)
        {
            int differ = instances.Count(x => g.Select(m => Summary(x.Doc, x.Class.Values[m.Index])).Distinct().Count() > 1);
            var copies = string.Join(", ", g.Select(m => names[m.Index]));
            Console.WriteLine($"    {g.Key,-22} {g.Count()} copies, differ in {differ} of {instances.Count}: {copies}");
        }
    }

    static string Type(MemberType t) => t.Kind switch
    {
        BinaryType.Primitive => t.Primitive.ToString(),
        BinaryType.String => "string",
        BinaryType.Class or BinaryType.SystemClass => Short(t.ClassName ?? "class"),
        _ => t.Kind.ToString(),
    };

    static string Short(string name)
    {
        int generic = name.IndexOf("[[", StringComparison.Ordinal);
        if (generic > 0) return Short(name[..generic]) + "<" + Short(name[(generic + 2)..name.IndexOf(',', generic)]) + ">";
        return name[(name.LastIndexOf('.') + 1)..];
    }

    static string Summary(NrbfDocument doc, NrbfValue value)
    {
        var v = doc.Resolve(value);
        switch (v)
        {
            case NrbfNull: return "null";
            case NrbfString s: return s.Value.Length > 24 ? $"\"{s.Value[..24]}…\"" : $"\"{s.Value}\"";
            case NrbfPrimitive p: return Convert.ToString(p.Value, CultureInfo.InvariantCulture) ?? "?";
            case NrbfArray a: return $"{a.ElementType.ClassName?.Split('.')[^1] ?? a.ElementType.Primitive.ToString()}[{a.TotalLength}]";
            case NrbfClass c when c.Has("value__") && c.Values.Length == 1: return $"{c.Metadata.ShortName}={Summary(doc, c["value__"])}";
            case NrbfClass c when c.Has("_size"): return $"{c.Metadata.ShortName}({Summary(doc, c["_size"])})";
            case NrbfClass c when c.Metadata.ShortName == "PBColor" && doc.Resolve(c["valueField"]) is NrbfClass color:
                return $"Color(known {Summary(doc, color["knownColor"])}, 0x{Convert.ToInt64(((NrbfPrimitive)doc.Resolve(color["value"])).Value):X8})";
            case NrbfClass c when c.Metadata.ShortName.StartsWith("PBResourceReference", StringComparison.Ordinal):
                return $"{c.Metadata.ShortName["PBResourceReference".Length..]}(\"{doc.String(c["PBResourceReference+resourceNameField"])}\")";
            case NrbfClass c: return c.Metadata.ShortName;
            default: return v.ToString() ?? "?";
        }
    }
}

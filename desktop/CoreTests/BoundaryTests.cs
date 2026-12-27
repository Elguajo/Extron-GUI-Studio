using System.Reflection;
using System.Reflection.Emit;
using Editor.Canvas;
using Editor.Core.Model;

internal static partial class Program
{
    // 05-008: what lets the window or the graphics API be replaced one day. The core knows neither; the canvas draws
    // with SkiaSharp and does not know how its surface reaches the screen. What is allowed is listed, not what is
    // forbidden: a list of forbidden names goes stale when an assembly is renamed.
    static void CheckBoundaries()
    {
        // The framework without WPF and Windows Forms
        static bool Framework(string name) => (name is "netstandard" or "mscorlib" || name.StartsWith("System.", StringComparison.Ordinal)) &&
            name != "System.Xaml" && !name.StartsWith("System.Windows", StringComparison.Ordinal);
        static string Others(Assembly assembly, params string[] allowed) =>
            string.Concat(assembly.GetReferencedAssemblies().Select(a => a.Name!).Where(a => !Framework(a) && !allowed.Contains(a)).Select(a => " " + a));

        string core = Others(typeof(Document).Assembly);
        Check(core.Length == 0, $"Core needs the framework alone: no canvas, no window, no SkiaSharp{core}");
        string canvas = Others(typeof(CanvasRenderer).Assembly, "Editor.Core", "SkiaSharp");
        Check(canvas.Length == 0, $"Canvas needs the core and SkiaSharp alone: no window{canvas}");
        CheckLayers(typeof(Document).Assembly);

        // One device maker's words stand where earlier versions are read and nowhere else (05-112, C3 and C4)
        var named = new[] { typeof(Document).Assembly, typeof(CanvasRenderer).Assembly }.SelectMany(assembly => assembly.GetTypes()).ToLookup(
            type => type.FullName!.StartsWith("Editor.Core.Model.EarlierVersions", StringComparison.Ordinal),
            type => (type.FullName, Said: string.Join(" | ", Texts(type).Where(text => new[] { "extron", "Extron", "Offline Page", "objectId", "controlId", "tlp-" }.Any(text.Contains)))));
        Check(named[true].Any(one => one.Said.Length > 0) && named[false].All(one => one.Said.Length == 0),
            $"no device maker is named in the core and the canvas{string.Concat(named[false].Where(one => one.Said.Length > 0).Select(one => $"\n  {one.FullName}: {one.Said}"))}");
    }

    // The texts a type's code holds
    static IEnumerable<string> Texts(Type type)
    {
        const BindingFlags all = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
            if (method.GetMethodBody()?.GetILAsByteArray() is { } il)
                foreach (var (code, at) in Codes(il))
                    if (code.OperandType == OperandType.InlineString) yield return method.Module.ResolveString(BitConverter.ToInt32(il, at));
    }

    // Inside the core: the model is under the editing, the editing under the panels, the panels under the agent.
    // What the compiled code names is checked; a constant or nameof leaves no trace there.
    static void CheckLayers(Assembly assembly)
    {
        string[] layers = [.. new[] { "Model", "Editing", "Panels", "Agent" }.Select(name => "Editor.Core." + name)];
        var types = assembly.GetTypes();
        // A renamed namespace would leave nothing to check
        Check(layers.All(layer => types.Any(type => type.Namespace == layer)), "layers: every one of them has types");
        var wrong = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var type in types)
        {
            int at = Array.IndexOf(layers, type.Namespace);
            if (at < 0) continue;
            foreach (var (member, used) in Uses(type))
                foreach (var one in TypesIn(used))
                    if (Array.IndexOf(layers, one.Namespace) > at) wrong.Add($"{type.FullName}.{member} → {one.FullName}");
        }
        Check(wrong.Count == 0, $"layers: the core's model, editing, panels and agent use only what is under them{string.Concat(wrong.Select(one => "\n  " + one))}");
    }

    // A type with what it is made of: of an array its element, of List<T> the T as well
    static IEnumerable<Type> TypesIn(Type type)
    {
        if (type.HasElementType) return TypesIn(type.GetElementType()!);
        return type.IsGenericType ? type.GetGenericArguments().SelectMany(TypesIn).Prepend(type) : [type];
    }

    // Every type a type's declaration and method bodies name, with the member that names it
    static IEnumerable<(string Member, Type Used)> Uses(Type type)
    {
        const BindingFlags all = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        if (type.BaseType is { } parent) yield return ("base", parent);
        foreach (var face in type.GetInterfaces()) yield return ("interface", face);
        foreach (var argument in type.GetGenericArguments())
            if (argument.IsGenericParameter)
                foreach (var bound in argument.GetGenericParameterConstraints()) yield return ("constraint", bound);
        foreach (var data in type.CustomAttributes) yield return ("attribute", data.AttributeType);
        foreach (var field in type.GetFields(all)) yield return (field.Name, field.FieldType);
        foreach (var property in type.GetProperties(all)) yield return (property.Name, property.PropertyType);
        foreach (var happening in type.GetEvents(all)) yield return (happening.Name, happening.EventHandlerType!);
        foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
        {
            foreach (var used in Signature(method)) yield return (method.Name, used);
            foreach (var data in method.CustomAttributes) yield return (method.Name, data.AttributeType);
            if (method.GetMethodBody() is not { } body) continue;
            foreach (var local in body.LocalVariables) yield return (method.Name, local.LocalType);
            foreach (var clause in body.ExceptionHandlingClauses)
                if (clause.Flags == ExceptionHandlingClauseOptions.Clause) yield return (method.Name, clause.CatchType!);
            foreach (var named in Named(method, body.GetILAsByteArray()!))
            {
                if (named is Type direct) { yield return (method.Name, direct); continue; }
                if (named.DeclaringType is { } owner) yield return (method.Name, owner);
                if (named is FieldInfo field) yield return (method.Name, field.FieldType);
                if (named is MethodBase called)
                    foreach (var used in Signature(called)) yield return (method.Name, used);
            }
        }
    }

    static IEnumerable<Type> Signature(MethodBase method)
    {
        foreach (var parameter in method.GetParameters()) yield return parameter.ParameterType;
        if (method is MethodInfo info) yield return info.ReturnType;
        if (method.IsGenericMethod)
            foreach (var argument in method.GetGenericArguments()) yield return argument;
    }

    // The members and types the instructions of a body point to by their metadata tokens
    static IEnumerable<MemberInfo> Named(MethodBase method, byte[] il)
    {
        var ofType = method.DeclaringType!.IsGenericType ? method.DeclaringType.GetGenericArguments() : null;
        var ofMethod = method.IsGenericMethod ? method.GetGenericArguments() : null;
        foreach (var (code, at) in Codes(il))
            if (code.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok)
                yield return method.Module.ResolveMember(BitConverter.ToInt32(il, at), ofType, ofMethod)!;
    }

    static readonly Dictionary<ushort, OpCode> OpCodesByValue = typeof(OpCodes).GetFields().Select(field => (OpCode)field.GetValue(null)!).ToDictionary(code => (ushort)code.Value);

    // The instructions of a body, each with the place of its operand
    static IEnumerable<(OpCode Code, int Operand)> Codes(byte[] il)
    {
        for (int at = 0; at < il.Length;)
        {
            // Two-byte codes start with 0xFE
            ushort value = il[at++];
            if (value == 0xFE) value = (ushort)(0xFE00 | il[at++]);
            var code = OpCodesByValue[value];
            yield return (code, at);
            at += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BitConverter.ToInt32(il, at),
                _ => 4
            };
        }
    }
}

using System.Buffers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Extron.Studio.Core;

// The text of a project file, stable for Git: two-space indent, LF, an array of numbers or strings on one line. Moving
// Mute changes only its "rect" line. Written straight as UTF-8: a string for every value took most of a save (05-019).
internal sealed class ProjectText
{
    private readonly ArrayBufferWriter<byte> text = new(1 << 16);
    private readonly Utf8JsonWriter values;     // one value at a time, into the same text
    private readonly Dictionary<string, byte[]> names = new(StringComparer.Ordinal);

    private ProjectText() =>
        values = new(text, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, SkipValidation = true });

    public static byte[] Format(JsonNode node)
    {
        var project = new ProjectText();
        project.Write(node, 0);
        project.text.Write("\n"u8);
        return project.text.WrittenSpan.ToArray();
    }

    private void Write(JsonNode? node, int depth)
    {
        switch (node)
        {
            case JsonObject { Count: > 0 } fields:
                text.Write("{"u8);
                bool first = true;
                foreach (var (name, value) in fields)
                {
                    Line(depth + 1, ref first);
                    text.Write(Name(name));
                    Write(value, depth + 1);
                }
                Line(depth);
                text.Write("}"u8);
                break;
            case JsonArray { Count: > 0 } items when items.Any(item => item is JsonObject { Count: > 0 } or JsonArray { Count: > 0 }):
                text.Write("["u8);
                first = true;
                foreach (var item in items)
                {
                    Line(depth + 1, ref first);
                    Write(item, depth + 1);
                }
                Line(depth);
                text.Write("]"u8);
                break;
            case JsonArray items:
                text.Write("["u8);
                for (int i = 0; i < items.Count; i++)
                {
                    if (i > 0) text.Write(", "u8);
                    Value(items[i]);
                }
                text.Write("]"u8);
                break;
            default:
                Value(node);
                break;
        }
    }

    private void Value(JsonNode? node)
    {
        if (node is null) { text.Write("null"u8); return; }
        values.Reset();
        node.WriteTo(values);
        values.Flush();
    }

    // "name": with what follows it. A project has few names, each many times.
    private byte[] Name(string name)
    {
        if (names.TryGetValue(name, out var known)) return known;
        var one = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(one, values.Options)) writer.WriteStringValue(name);
        one.Write(": "u8);
        return names[name] = one.WrittenSpan.ToArray();
    }

    private void Line(int depth, ref bool first)
    {
        if (!first) text.Write(","u8);
        first = false;
        Line(depth);
    }

    private void Line(int depth)
    {
        var line = text.GetSpan(1 + 2 * depth)[..(1 + 2 * depth)];
        line.Fill((byte)' ');
        line[0] = (byte)'\n';
        text.Advance(line.Length);
    }
}

using System.IO;
using System.Text.Json.Nodes;

// The numbers of a page or a layer that came with a project of versions 1 to 3 (docs/schema-4.ru.md)
internal static class NodeIds
{
    public static int? FindId(this JsonNode element, string field) => element["integrations"]?["extron"]?["ids"]?[field]?.GetValue<int>();

    public static int Id(this JsonNode element, string field) => element.FindId(field) ?? throw new InvalidDataException($"'{element["key"]}' has no {field}.");
}

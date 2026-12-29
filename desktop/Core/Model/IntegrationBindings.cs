using System.Text.Json.Nodes;

namespace Editor.Core.Model;

// A project integration may opt into the common binding envelope. Its payload and version belong to the vendor.
internal static class IntegrationBindings
{
    internal const string Format = "jilo/bindings-1";

    internal static void Check(JsonObject document)
    {
        foreach (var _ in Entries(document)) { }
    }

    // A missing target is valid: keeping the binding lets the editor report it and undo the deletion.
    internal static IEnumerable<(string Integration, int Version, JsonObject Binding)> Entries(JsonObject document)
    {
        Integrations.Check(document);
        if (document[Integrations.Field] is not JsonObject integrations) yield break;
        foreach (var (vendor, node) in integrations)
        {
            if (node is not JsonObject integration || !integration.ContainsKey("bindingFormat")) continue;
            if (Text(integration["bindingFormat"]) != Format)
                throw Invalid(vendor, "bindingFormat");
            if (integration["version"] is not JsonValue versionNode || !versionNode.TryGetValue<int>(out int version) || version <= 0)
                throw Invalid(vendor, "version");
            if (integration["bindings"] is not JsonArray bindings) throw Invalid(vendor, "bindings");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in bindings)
            {
                if (item is not JsonObject binding || Text(binding["key"]) is not { } key ||
                    !DocumentRules.IsKey(key) || !keys.Add(key) || !DocumentRules.IsKey(Text(binding["target"])) ||
                    binding["data"] is not JsonObject)
                    throw Invalid(vendor, "binding");
                yield return (vendor, version, binding);
            }
        }
    }

    private static string? Text(JsonNode? node) => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static InvalidDataException Invalid(string vendor, string field) =>
        new($"Invalid or unsupported '{field}' in integration '{vendor}'.");
}

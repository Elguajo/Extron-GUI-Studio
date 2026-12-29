using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Editor.Core.Model;

namespace Extron.Studio.Export;

public sealed record ExportResult(string Profile, string Path, int Checks, string Sha256);

// Studio writes the EXUI/5 package itself; checking it and converting it to GDL is the job of ExporterKit,
// found at run time (04-013). Studio-side refusals come first, so they work without the kit.
public static class StudioExporter
{
    // What EXUI/5 carries; a kind added to the catalog is refused until the package and the kit know it
    private static readonly string[] Supported = ["shape", "label", "button", "slider"];

    public static ExportResult ExportGdl(Document document, string output, string registry)
    {
        RequireNew(output, ".gdl");
        using var temp = new TemporaryPackage();
        WritePackage(document, temp.FileName);
        return ConvertExui(temp.FileName, output, registry);
    }

    // The kit verifies the generated container and publishes its report alongside the GDL.
    public static ExportResult ConvertExui(string package, string output, string registry)
    {
        RequireNew(output, ".gdl");
        if (string.IsNullOrWhiteSpace(registry))
            throw new InvalidDataException("Choose a donors.json registry.");
        var kit = ExporterKit.Require();
        var stdout = kit.Run("convert-package", Path.GetFullPath(package), Path.GetFullPath(output),
            "--registry", Path.GetFullPath(registry));
        JsonNode? report;
        try { report = JsonNode.Parse(stdout); }
        catch (JsonException) { throw new InvalidDataException($"Unexpected ExporterKit output: {stdout.Trim()}"); }
        var checks = report?["checks"]?.GetValue<string>().Split(' ')[0].Split('/');
        if (report is null || checks is not [var passed, var total] || passed != total)
            throw new InvalidDataException($"ExporterKit did not confirm every check: {report?["checks"]}");
        return new(report["Profile"]!.GetValue<string>(), report["Output"]!.GetValue<string>(), int.Parse(total),
            report["OutputSha256"]!.GetValue<string>());
    }

    public static void ExportExui(Document document, string output)
    {
        RequireNew(output, ".exui");
        using var temp = new TemporaryPackage(Path.GetDirectoryName(Path.GetFullPath(output)));
        WritePackage(document, temp.FileName);
        ExporterKit.Require().Run("validate-package", temp.FileName);
        File.Move(temp.FileName, output);
    }

    private static void RequireNew(string output, string extension)
    {
        if (!Path.GetExtension(output).Equals(extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Expected {extension} output.");
        if (File.Exists(output)) throw new IOException($"The file already exists. Choose a new name. {output}");
    }

    private static void WritePackage(Document document, string path)
    {
        if (document.Preset is null) throw new InvalidDataException("Choose a touch panel first: the canvas has a size of its own.");
        if (document.Behavior is not null)
            throw new InvalidDataException("Studio/2 projects cannot be exported yet. Keep pages and links in the Studio format.");
        var data = GdlSource.Of(document);
        // EXUI has no project binding section, so it cannot carry an Extron binding contract.
        if ((data["integrations"] as JsonObject)?["extron"] is JsonObject extron && extron.ContainsKey("bindingFormat"))
            throw new InvalidDataException("Extron project bindings cannot be exported to EXUI yet.");
        var elements = data["layers"]!.AsArray();
        foreach (var node in elements)
        {
            var layer = node as JsonObject ?? throw new InvalidDataException("Expected a layer.");
            if (layer["kind"]?.GetValue<string>() is not { } kind || !Supported.Contains(kind))
                throw new InvalidDataException($"Unsupported layer: {layer["name"]}");
            if (!ControlCatalog.Get(kind).HasStates) continue;
            var states = layer["states"] as JsonObject;
            if (states?.Count != 3) throw new InvalidDataException("Expected normal, feedback and pressed states.");
            var ordered = new JsonArray();
            foreach (string role in new[] { "normal", "feedback", "pressed" })
            {
                var state = states[role]?.DeepClone() as JsonObject
                    ?? throw new InvalidDataException($"Missing button state {role}.");
                state["role"] = role;
                state["stateId"] = ordered.Count;
                ordered.Add(state);
            }
            layer["states"] = ordered;
            layer["press"] = states["pressed"]!["name"]?.GetValue<string>();
        }
        var manifest = new { schema = "exui/5", profile = data["profile"], screen = "screen.json", resources = Array.Empty<string>() };
        var screen = new { schema = "exui-screen/5", project = new { name = data["name"] }, page = data["page"], assets = Array.Empty<string>(), elements };
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        using (var entry = archive.CreateEntry("manifest.json").Open()) JsonSerializer.Serialize(entry, manifest);
        using (var entry = archive.CreateEntry("screen.json").Open()) JsonSerializer.Serialize(entry, screen);
    }

    private sealed class TemporaryPackage(string? directory = null) : IDisposable
    {
        public string FileName { get; } = Path.Combine(directory ?? Path.GetTempPath(), $"{Guid.NewGuid():N}.exui");
        public void Dispose()
        {
            try { File.Delete(FileName); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

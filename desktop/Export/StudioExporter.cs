using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using Extron.Studio.Core;
using ExtronExporter.Adapter;
using ExtronExporter.Screen;

namespace Extron.Studio.Export;

public sealed record ExportResult(string Profile, string Path, int Checks, string Sha256);

public static class StudioExporter
{
    public static ExportResult ExportGdl(StudioDocument document, string output, string registry)
    {
        RequireNew(output, ".gdl");
        using var temp = new TemporaryPackage();
        WritePackage(document, temp.FileName);
        return ConvertExui(temp.FileName, output, registry);
    }

    // The adapter verifies the generated container and publishes its report alongside the GDL.
    public static ExportResult ConvertExui(string package, string output, string registry)
    {
        RequireNew(output, ".gdl");
        if (string.IsNullOrWhiteSpace(registry))
            throw new InvalidDataException("Выберите реестр donors.json.");
        var donors = DonorRegistry.Load(registry);
        var report = PackageGenerator.Generate(donors, package, output, new ExtronAdapter(AdapterOptions.Default()));
        var generation = report.Generation;
        return new(report.Profile, generation.Output, generation.Checks.Count, generation.OutputSha256);
    }

    public static void ExportExui(StudioDocument document, string output)
    {
        RequireNew(output, ".exui");
        using var temp = new TemporaryPackage(Path.GetDirectoryName(Path.GetFullPath(output)));
        WritePackage(document, temp.FileName);
        using (ExuiPackage.Load(temp.FileName)) { }
        File.Move(temp.FileName, output);
    }

    private static void RequireNew(string output, string extension)
    {
        if (!Path.GetExtension(output).Equals(extension, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Expected {extension} output.");
        if (File.Exists(output)) throw new IOException($"Файл уже существует. Выберите новое имя. {output}");
    }

    private static void WritePackage(StudioDocument document, string path)
    {
        if (document.Behavior is not null)
            throw new InvalidDataException("Экспорт проектов Studio/2 пока недоступен. Чтобы сохранить страницы и связи, используйте формат Studio.");
        var data = document.Snapshot();
        var elements = data["layers"]!.AsArray();
        foreach (var node in elements)
        {
            var layer = node as JsonObject ?? throw new InvalidDataException("Expected a layer.");
            switch (layer["kind"]?.GetValue<string>())
            {
                case "shape": case "label": case "slider": break;
                case "button":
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
                    break;
                default: throw new InvalidDataException($"Unsupported layer: {layer["name"]}");
            }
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

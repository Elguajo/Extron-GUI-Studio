using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Extron.Studio.Export;

/// <summary>Export is unavailable on this machine: no ExporterKit, or no .NET host to run it.</summary>
public sealed class ExporterUnavailableException(string message) : InvalidOperationException(message);

/// <summary>
/// The figma-extron-exporter 0.8.8 kit found at run time. Studio never links Extron assemblies: it runs the kit's
/// own command line (Extron.Cli.dll) in a separate process, so one build works with or without the kit (04-013).
/// </summary>
public sealed record ExporterKit(string Directory, string Dotnet)
{
    /// <summary>Environment variable with the kit's cli folder. When set, it is the only place searched.</summary>
    public const string Variable = "ExporterKit";
    public const string Cli = "Extron.Cli.dll";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(15);

    /// <summary>The kit, or null with the reason in <paramref name="problem"/>.</summary>
    public static ExporterKit? Find(out string problem)
    {
        var explicitDir = Environment.GetEnvironmentVariable(Variable);
        var candidates = string.IsNullOrWhiteSpace(explicitDir) ? Candidates() : [explicitDir.Trim()];
        var dir = candidates.FirstOrDefault(IsKit);
        if (dir is null)
        {
            problem = string.IsNullOrWhiteSpace(explicitDir)
                ? $"ExporterKit not found. Set {Variable} to the kit's cli folder or put the kit in {Path.Combine(AppContext.BaseDirectory, "exporter")}."
                : $"{Variable} = {explicitDir} has no {Cli}.";
            return null;
        }
        var dotnet = FindDotnet();
        if (dotnet is null)
        {
            problem = "dotnet.exe not found: install the .NET 10 runtime x64.";
            return null;
        }
        problem = "";
        return new(Path.GetFullPath(dir), dotnet);
    }

    public static ExporterKit Require() =>
        Find(out var problem) ?? throw new ExporterUnavailableException(problem);

    private static bool IsKit(string dir) =>
        File.Exists(Path.Combine(dir, Cli)) && File.Exists(Path.Combine(dir, "Extron.Adapter.dll"));

    // Next to the editor, then the sibling figma-extron-exporter checkout used for development.
    private static IEnumerable<string> Candidates()
    {
        yield return Path.Combine(AppContext.BaseDirectory, "exporter");
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder != null; folder = folder.Parent)
        {
            if (!File.Exists(Path.Combine(folder.FullName, "desktop", "Windows", "Studio.Windows.csproj"))) continue;
            yield return Path.GetFullPath(Path.Combine(folder.FullName, "..", "figma-extron-exporter",
                "output", "releases", "0.8.8", "smoke-kit", "cli"));
            yield break;
        }
    }

    // The host that runs Studio: shared\Microsoft.NETCore.App\<version>\ sits three levels below dotnet.exe.
    private static string? FindDotnet()
    {
        var runtime = new DirectoryInfo(RuntimeEnvironment.GetRuntimeDirectory());
        var roots = new[]
        {
            runtime.Parent?.Parent?.Parent?.FullName,
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet"),
        };
        return roots.Where(r => !string.IsNullOrEmpty(r)).Select(r => Path.Combine(r!, "dotnet.exe")).FirstOrDefault(File.Exists);
    }

    /// <summary>Runs one kit command. A non-zero exit becomes InvalidDataException with the kit's own message.</summary>
    public string Run(params string[] args)
    {
        var start = new ProcessStartInfo(Dotnet)
        {
            WorkingDirectory = Directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(Path.Combine(Directory, Cli));
        foreach (var arg in args) start.ArgumentList.Add(arg);
        using var process = Process.Start(start) ?? throw new ExporterUnavailableException($"Could not start {Dotnet}.");
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(Timeout))
        {
            process.Kill(entireProcessTree: true);
            throw new IOException($"ExporterKit did not finish within {Timeout.TotalMinutes:0} minutes.");
        }
        if (process.ExitCode != 0)
        {
            var message = errors.Result.Trim();
            throw new InvalidDataException(message.Length > 0 ? message : $"ExporterKit exited with code {process.ExitCode}.");
        }
        return output.Result;
    }
}

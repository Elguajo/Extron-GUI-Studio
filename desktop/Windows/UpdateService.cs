using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Editor.Windows;

internal sealed record UpdateOffer(string Version, string FileName, long Size, string Sha256, Uri Download);

// The installer is a release asset. Only a signed description can select its version, size and digest.
internal sealed class UpdateService(HttpClient http, Product product, string current, string publicKey)
{
    private sealed record Feed(string Product, string Version, string Tag, long Size, string Sha256, string Signature);
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromMinutes(15), MaxResponseContentBufferSize = 16384 };
    private static readonly Regex Release = new(@"^\d+\.\d+\.\d+(?:-(?:dev|preview)(?:\.\d+)?)?\z", RegexOptions.CultureInvariant);
    private readonly string channel = current.Contains('-') ? "dev" : "stable";

    internal static UpdateService? Installed()
    {
        var product = Edition.Current;
        using var key = typeof(UpdateService).Assembly.GetManifestResourceStream("update.pub");
        if (key is null || !Release.IsMatch(EditorWindow.AppVersion)) return null;
        using var registration = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + product.Name);
        if (registration?.GetValue("InstallLocation") is not string folder ||
            !string.Equals(Environment.ProcessPath, Path.Combine(folder, product.Executable + ".exe"), StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(Path.Combine(folder, "Uninstall.exe"))) return null;
        using var reader = new StreamReader(key);
        return new(Client, product, EditorWindow.AppVersion, reader.ReadToEnd());
    }

    private static (Version Number, int Revision) Order(string version)
    {
        var parts = version.Split('-');
        return (Version.Parse(parts[0]), parts.Length == 2 && parts[1].Split('.') is [_, var revision] ? int.Parse(revision) : 0);
    }

    internal async Task<UpdateOffer?> CheckAsync(CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        string root = product.Links.Repository.TrimEnd('/') + "/releases/download/";
        string json = await http.GetStringAsync(root + "updates/" + channel + ".json", timeout.Token).ConfigureAwait(false);
        var feed = JsonSerializer.Deserialize<Feed>(json, new JsonSerializerOptions { RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true })
            ?? throw new InvalidDataException();
        if (feed.Product != product.Executable || !Release.IsMatch(feed.Version) ||
            feed.Version.Contains('-') != current.Contains('-') || feed.Tag != "v" + feed.Version && feed.Tag != feed.Version ||
            feed.Size is <= 0 or > 1073741824 || !Regex.IsMatch(feed.Sha256, @"^[0-9A-F]{64}\z"))
            throw new InvalidDataException();
        using var signer = ECDsa.Create();
        signer.ImportFromPem(publicKey);
        string message = FormattableString.Invariant($"{feed.Product}\n{feed.Version}\n{feed.Tag}\n{feed.Size}\n{feed.Sha256}");
        if (!signer.VerifyData(Encoding.UTF8.GetBytes(message), Convert.FromBase64String(feed.Signature), HashAlgorithmName.SHA256))
            throw new CryptographicException();
        if (Order(feed.Version).CompareTo(Order(current)) <= 0) return null;
        string name = product.Name.Replace(' ', '-') + "-Setup-" + feed.Version + ".exe";
        return new(feed.Version, name, feed.Size, feed.Sha256, new Uri(root + feed.Tag + "/" + name));
    }

    internal async Task<string> DownloadAsync(UpdateOffer offer, string folder, IProgress<int> progress, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromMinutes(15));
        using var response = await http.GetAsync(offer.Download, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength is long size && size != offer.Size) throw new InvalidDataException();
        using var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".exe");
        try
        {
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            byte[] buffer = new byte[81920];
            long received = 0;
            int last = -1;
            while (await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false) is > 0 and var count)
            {
                received += count;
                if (received > offer.Size) throw new InvalidDataException();
                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token).ConfigureAwait(false);
                int percent = (int)(received * 100 / offer.Size);
                if (percent != last) progress.Report(last = percent);
            }
            if (received != offer.Size || Convert.ToHexString(hash.GetHashAndReset()) != offer.Sha256) throw new InvalidDataException();
            return path;
        }
        catch
        {
            Discard(path);
            throw;
        }
    }

    internal static void Discard(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

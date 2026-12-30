using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Editor.Windows;

internal static partial class Program
{
    private sealed class UpdateServer : HttpMessageHandler
    {
        internal string Feed = "";
        internal byte[] Setup = [1, 2, 3, 4];
        internal Uri? Requested;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requested = request.RequestUri!;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Requested.AbsolutePath.EndsWith(".json") ? new StringContent(Feed) : new ByteArrayContent(Setup)
            });
        }
    }

    static void CheckUpdates(string dir)
    {
        var server = new UpdateServer();
        using var http = new HttpClient(server);
        using var key = ECDsa.Create();
        var product = Edition.Current;
        if (Environment.GetEnvironmentVariable("EDITOR_TEST_FEED") is { Length: > 0 } feedPath)
        {
            using var reader = new StreamReader(typeof(EditorWindow).Assembly.GetManifestResourceStream("update.pub")!);
            var packaged = new UpdateService(http, product, "0.0.0-dev", reader.ReadToEnd());
            server.Feed = File.ReadAllText(feedPath);
            var release = packaged.CheckAsync(default).GetAwaiter().GetResult()!;
            string path = Path.Combine(Path.GetDirectoryName(feedPath)!, "..", "..", release.FileName);
            server.Setup = File.ReadAllBytes(path);
            var verified = packaged.DownloadAsync(release, dir, new Progress<int>(), default).GetAwaiter().GetResult();
            Check(new FileInfo(verified).Length == release.Size, "updates: release key and actual installer verified");
            server.Setup = [1, 2, 3, 4];
        }
        var service = new UpdateService(http, product, "1.0.0-dev.1", key.ExportSubjectPublicKeyInfoPem());
        void Feed(string version, string? other = null)
        {
            string name = other ?? product.Executable;
            string hash = Convert.ToHexString(SHA256.HashData(server.Setup));
            string message = $"{name}\n{version}\nv{version}\n4\n{hash}";
            server.Feed = JsonSerializer.Serialize(new
            {
                Product = name, Version = version, Tag = "v" + version, Size = 4, Sha256 = hash,
                Signature = Convert.ToBase64String(key.SignData(Encoding.UTF8.GetBytes(message), HashAlgorithmName.SHA256))
            });
        }
        bool Rejected()
        {
            try { service.CheckAsync(default).GetAwaiter().GetResult(); return false; }
            catch (Exception ex) when (ex is InvalidDataException or CryptographicException) { return true; }
        }
        Feed("1.0.0-dev.1");
        Check(service.CheckAsync(default).GetAwaiter().GetResult() is null, "updates: installed version stays hidden");
        Feed("1.1.0");
        Check(Rejected(), "updates: stable cannot enter the dev channel");
        Feed("1.1.0-preview", "AnotherProduct");
        Check(Rejected(), "updates: a signed release for a different product is refused");
        Feed("1.1.0-preview");
        server.Feed = server.Feed.Replace("1.1.0", "1.2.0");
        Check(Rejected(), "updates: tampered release refused");
        Feed("1.0.0-dev.10");
        var offer = service.CheckAsync(default).GetAwaiter().GetResult()!;
        Check(server.Requested!.AbsoluteUri == product.Links.Repository + "/releases/download/updates/dev.json" &&
            offer.Download.AbsoluteUri == product.Links.Repository + "/releases/download/v1.0.0-dev.10/" +
            product.Name.Replace(' ', '-') + "-Setup-1.0.0-dev.10.exe", "updates: edition repository, exact setup and numeric revision");
        server.Setup[0]++;
        string cache = Path.Combine(dir, "bad");
        bool refused = false;
        try { service.DownloadAsync(offer, cache, new Progress<int>(), default).GetAwaiter().GetResult(); }
        catch (InvalidDataException) { refused = true; }
        Check(refused && !Directory.EnumerateFiles(cache).Any(), "updates: corrupt file removed");
        server.Setup[0]--;
        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false };
        var button = (Button)window.FindName("UpdateButton");
        Check(button.Visibility == Visibility.Collapsed, "updates: no button before a verified offer");
        window.SetupUpdates(service);
        window.Show();
        void Wait(Func<bool> done)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && clock.Elapsed.TotalSeconds < 5)
                window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        }
        Wait(() => button.IsVisible);
        Check(button.IsVisible && button.IsEnabled, "updates: available in title bar");
        window.Dispatcher.InvokeAsync(() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
        window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Wait(() => button.IsEnabled);
        Check(button.IsEnabled && Equals(button.Content, Loc.T("UpdateRestart")), "updates: ready only after verification");
        string downloads = Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Updates");
        Check(Directory.EnumerateFiles(downloads, "*.exe", SearchOption.AllDirectories).Count() == 1, "updates: verified installer staged");
        window.CreateProject(Path.Combine(dir, "Update" + product.Extension), product.Presets.FirstOrDefault()?.Key ?? "portrait");
        window.Session.AddScreen(false);
        Answer(() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)), dialog => Press(dialog, "CancelButton"));
        Check(window.IsVisible && window.Modified, "updates: cancelling close keeps unsaved edits and does not install");
        Answer(window.Close, dialog => Press(dialog, "SecondaryButton"));
        Check(!Directory.EnumerateFiles(downloads, "*.exe", SearchOption.AllDirectories).Any(),
            "updates: ordinary exit after cancellation removes the pending installer");
    }
}

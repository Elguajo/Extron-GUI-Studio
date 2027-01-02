using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Editor.Windows;

internal static partial class Program
{
    private sealed class UpdateServer : HttpMessageHandler
    {
        internal string Feed = "";
        internal byte[] Setup = [1, 2, 3, 4];
        internal Uri? Requested;
        internal TaskCompletionSource? Hold;  // the setup stops after its half until this is set
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requested = request.RequestUri!;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = Requested.AbsolutePath.EndsWith(".json") ? new StringContent(Feed) : Hold is { } hold ? new StreamContent(new HalfStream(Setup, hold.Task)) : new ByteArrayContent(Setup)
            });
        }
    }

    private sealed class HalfStream(byte[] data, Task hold) : MemoryStream(data)
    {
        public override bool CanSeek => false;  // or its length is asked for
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (Position == 0) return Read(buffer.Span[..2]);
            await hold.WaitAsync(token);
            return Read(buffer.Span);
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
        var window = new EditorWindow(null) { ShowActivated = false, ShowInTaskbar = false, Width = 1200, Height = 760 };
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
        var label = (FrameworkElement)window.FindName("UpdateLabel");
        var word = (TextBlock)window.FindName("UpdateText");
        var version = (TextBlock)window.FindName("HomeVersionText");
        bool Seen(string name) => ((UIElement)window.FindName(name)).IsVisible;
        bool Whole()
        {
            var free = new TextBlock { Text = word.Text, FontFamily = word.FontFamily, FontSize = word.FontSize, FontWeight = word.FontWeight, Padding = word.Padding };
            free.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return label.ActualWidth > free.DesiredSize.Width - 1;
        }
        bool Painted(string key) => Equals(button.Background, window.FindResource(key));
        void Turn(bool open)
        {
            window.OpenUpdate(open);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Wait(() => clock.ElapsedMilliseconds > 300);  // it slides for 140 ms
        }
        // EDITOR_SHOTS names a folder for pictures of the home page and of the bottom of its side
        void Shot(string name)
        {
            if (Environment.GetEnvironmentVariable("EDITOR_SHOTS") is not { Length: > 0 } to) return;
            Directory.CreateDirectory(to);
            foreach (string theme in Theme.Names)
                foreach (string language in Loc.Languages)
                    foreach (bool open in new[] { false, true })
                    {
                        Theme.Apply(theme);
                        Loc.Instance.Language = language;
                        Turn(open);
                        window.UpdateLayout();
                        BitmapSource Picture(string part)
                        {
                            var seen = (FrameworkElement)window.FindName(part);
                            var image = new RenderTargetBitmap((int)seen.ActualWidth * 2, (int)seen.ActualHeight * 2, 192, 192, System.Windows.Media.PixelFormats.Pbgra32);
                            image.Render(seen);
                            return image;
                        }
                        void Save(BitmapSource image, string what)
                        {
                            var png = new PngBitmapEncoder { Frames = { BitmapFrame.Create(image) } };
                            using var stream = File.Create(Path.Combine(to, $"{what}-{theme}-{language}-{name}-{(open ? "open" : "closed")}.png"));
                            png.Save(stream);
                        }
                        var side = Picture("HomeSide");
                        Save(new CroppedBitmap(side, new(0, side.PixelHeight - 120, side.PixelWidth, 120)), "update");
                        if (name == "available") Save(Picture("TopRoot"), "home");
                    }
            Theme.Apply(Theme.Default);
            Loc.Instance.Language = "en";
            Turn(false);
        }
        window.ShowWelcome();
        Wait(() => button.IsVisible && button.ActualWidth > 0);
        string whole = $"{Edition.Name} {EditorWindow.AppVersion}";
        Check(button.IsVisible && Math.Abs(button.ActualWidth - 28) < 1 && Seen("UpdateDot") && !Seen("UpdateRing") && version.Text == whole, "updates: an icon with a dot beside the version");
        Turn(true);
        Check(Painted("Accent") && word.Text == Loc.T("Update") && Whole() && !Seen("UpdateDot") && version.Text == EditorWindow.AppVersion, "updates: under the mouse it opens into the word, the version gives its name's place");
        Turn(false);
        Check(Math.Abs(button.ActualWidth - 28) < 1 && version.Text == whole, "updates: without the mouse it is the icon again");
        Shot("available");
        server.Hold = new();
        void Click() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        window.Dispatcher.InvokeAsync(Click);
        Wait(() => AutomationProperties.GetName(button) == Loc.Format("UpdateProgress", 50));
        Check(Seen("UpdateRing") && !Seen("UpdateDot") && !Seen("UpdateIcon"), "updates: closed, a ring shows the download");
        Turn(true);
        Check(Painted("Panel2") && Seen("UpdateLine") && Seen("UpdateIcon") && !Seen("UpdateRing") &&
            ((System.Windows.Media.ScaleTransform)window.FindName("UpdateLineScale")).ScaleX == 0.5, "updates: open, a line under the word shows the download");
        Click();
        Check(AutomationProperties.GetName(button) == Loc.Format("UpdateProgress", 50) && window.IsVisible, "updates: a click during the download does nothing");
        Shot("loading");
        Turn(true);
        server.Hold.SetResult();
        Wait(() => AutomationProperties.GetName(button) == Loc.T("UpdateRestart"));
        Check(AutomationProperties.GetName(button) == Loc.T("UpdateRestart") && Painted("Accent") && !Seen("UpdateLine"), "updates: ready only after verification");
        Turn(false);
        Check(Seen("UpdateDot") && !Seen("UpdateRing"), "updates: ready, the icon has its dot again");
        Shot("ready");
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

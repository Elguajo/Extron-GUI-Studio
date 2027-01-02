using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Editor.Windows;

public partial class EditorWindow
{
    private UpdateOffer? update;
    private int? downloadPercent;
    private string? installer;
    private bool restartForUpdate;
    private bool updateOpen, updateWanted;  // the word is seen; it is to be seen, once the button has slid

    internal void SetupUpdates(UpdateService service)
    {
        var stop = new CancellationTokenSource();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromHours(6) };
        async void Check(object? sender, EventArgs args)
        {
            Loaded -= Check;
            timer.Stop();
            try
            {
                update = await service.CheckAsync(stop.Token);
                if (!stop.IsCancellationRequested) LabelUpdate();
            }
            catch (Exception ex) when (UpdateError(ex)) { Trace.TraceWarning("Update check: {0}", ex.Message); }
            if (update is null && !stop.IsCancellationRequested) timer.Start();
        }
        Loaded += Check;
        timer.Tick += Check;
        UpdateButton.MouseEnter += (_, _) => TurnUpdate();
        UpdateButton.MouseLeave += (_, _) => TurnUpdate();
        UpdateButton.IsKeyboardFocusedChanged += (_, _) => TurnUpdate();
        UpdateButton.Click += async (_, _) =>
        {
            if (update is null || downloadPercent.HasValue) return;
            if (installer is not null)
            {
                restartForUpdate = true;
                try { Close(); }
                finally { restartForUpdate = false; }
                return;
            }
            downloadPercent = 0;
            LabelUpdate();
            var progress = new Progress<int>(percent =>
            {
                if (downloadPercent.HasValue && !stop.IsCancellationRequested) { downloadPercent = percent; LabelUpdate(); }
            });
            try
            {
                string folder = Path.Combine(Path.GetDirectoryName(AppSettings.DefaultPath)!, "Updates", Guid.NewGuid().ToString("N"));
                installer = await service.DownloadAsync(update, folder, progress, stop.Token);
                if (stop.IsCancellationRequested) UpdateService.Discard(installer);
            }
            catch (Exception ex) when (UpdateError(ex))
            {
                if (!stop.IsCancellationRequested) Warn(Loc.T("UpdateFailed"));
            }
            finally { downloadPercent = null; LabelUpdate(); }
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            stop.Cancel();
            if (installer is null) return;
            if (!restartForUpdate) { UpdateService.Discard(installer); return; }
            try { LaunchInstaller(installer, update!); }
            catch (Exception ex) when (UpdateError(ex))
            {
                new Dialog(new Window(), Edition.Name, Loc.T("UpdateFailed"), Loc.T("Ok")).ShowDialog();
            }
        };
    }

    private static bool UpdateError(Exception ex) => FileError(ex) || ex is System.Net.Http.HttpRequestException or OperationCanceledException
        or System.Security.Cryptography.CryptographicException or System.ComponentModel.Win32Exception;

    private void LabelUpdate()
    {
        if (update is null) return;
        string state = downloadPercent.HasValue ? "UpdateProgress" : installer is null ? "UpdateAvailable" : "UpdateRestart";
        Tip.Set(UpdateButton, Edition.Name + " " + update.Version, rest: "\n" + Loc.T(state + "Note"));
        AutomationProperties.SetName(UpdateButton, downloadPercent is int percent ? Loc.Format(state, percent) : Loc.T(state));
        UpdateButton.Visibility = Visibility.Visible;
        if (updateOpen) OpenUpdate(updateWanted);  // the word of another language is as wide as it is
        DrawUpdate();
    }

    // Open under the mouse and for the keys. A click leaves the focus here, which alone does not hold it open.
    private void TurnUpdate() => OpenUpdate(UpdateButton.IsMouseOver || UpdateButton.IsKeyboardFocused && InputManager.Current.MostRecentInputDevice is KeyboardDevice);

    // The plate keeps its look until it has closed
    internal void OpenUpdate(bool open)
    {
        updateWanted = open;
        if (open) { updateOpen = true; DrawUpdate(); }
        UpdateText.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = open ? UpdateText.DesiredSize.Width : 0;
        void Done()
        {
            if (updateWanted) return;
            updateOpen = false;
            DrawUpdate();
        }
        if (!SystemParameters.ClientAreaAnimation)
        {
            UpdateLabel.BeginAnimation(WidthProperty, null);
            UpdateLabel.Width = width;
            Done();
            return;
        }
        var slide = new DoubleAnimation(width, TimeSpan.FromMilliseconds(140)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        slide.Completed += (_, _) => Done();
        UpdateLabel.BeginAnimation(WidthProperty, slide);
    }

    // Closed: the icon and a dot, or a ring as the download goes. Open: the word on accent, or over a line that grows.
    private void DrawUpdate()
    {
        bool loading = downloadPercent.HasValue;
        double part = (downloadPercent ?? 0) / 100.0;
        if (updateOpen) UpdateButton.Themed(BackgroundProperty, loading ? "Panel2" : "Accent");
        else UpdateButton.Background = Brushes.Transparent;
        UpdateButton.Themed(ForegroundProperty, !updateOpen ? "Soft" : loading ? "Text" : "OnAccent");
        static Visibility Seen(bool seen) => seen ? Visibility.Visible : Visibility.Collapsed;
        UpdateIcon.Visibility = Seen(updateOpen || !loading);
        UpdateDot.Visibility = Seen(!updateOpen && !loading);
        UpdateRing.Visibility = Seen(!updateOpen && loading);
        UpdateLine.Visibility = Seen(updateOpen && loading);
        UpdateLineScale.ScaleX = part;
        // In strokes' widths, as WPF counts dashes: the circle is 12.4 across
        UpdateArc.StrokeDashArray = [part * Math.PI * 12.4 / 1.6, 100];
        LabelVersion();
    }

    private void LaunchInstaller(string setup, UpdateOffer offer)
    {
        using var script = new StreamReader(typeof(EditorWindow).Assembly.GetManifestResourceStream("InstallUpdate.ps1")!);
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"))
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(setup)!,
            ArgumentList = { "-NoProfile", "-NonInteractive", "-Command", script.ReadToEnd() }
        };
        start.Environment["EDITOR_UPDATE"] = JsonSerializer.Serialize(new
        {
            Id = Environment.ProcessId, Exe = Environment.ProcessPath, Setup = setup, Hash = offer.Sha256,
            Edition.Name, Current = AppVersion, offer.Version, Failure = Loc.T("UpdateFailed"),
            Files = Projects.Select(p => p.File?.Path).OfType<string>().ToArray()
        });
        Process.Start(start)?.Dispose();
    }
}

using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;

namespace Editor.Windows;

public partial class EditorWindow
{
    private UpdateOffer? update;
    private int? downloadPercent;
    private string? installer;
    private bool restartForUpdate;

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
        string text = downloadPercent is int percent ? Loc.Format("UpdateProgress", percent)
            : Loc.T(installer is null ? "UpdateAvailable" : "UpdateRestart");
        UpdateButton.Content = text;
        UpdateButton.ToolTip = Edition.Name + " " + update.Version;
        AutomationProperties.SetName(UpdateButton, text);
        UpdateButton.IsEnabled = !downloadPercent.HasValue;
        UpdateButton.Visibility = Visibility.Visible;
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

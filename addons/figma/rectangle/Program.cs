using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using Editor.Core.Model;
using Editor.Windows;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

static class Program
{
    [STAThread]
    static void Main()
    {
        var temp = Directory.CreateTempSubdirectory("StudioRectangle-");
        Environment.SetEnvironmentVariable("JILO_SETTINGS", Path.Combine(temp.FullName, "settings.json"));
        var app = new Application();
        var window = new EditorWindow(null);
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(k => k.Listen(System.Net.IPAddress.Loopback, 38479));
        var server = builder.Build();
        server.UseWebSockets();
        string code = RandomNumberGenerator.GetInt32(10000000, 100000000).ToString();
        int paired = 0;
        server.MapGet("/rectangle", async (HttpContext ctx) =>
        {
            if (!ctx.WebSockets.IsWebSocketRequest || ctx.Request.Host.Value != "localhost:38479")
            {
                ctx.Response.StatusCode = 400;
                return;
            }
            using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var token = timeout.Token;
            async Task<JsonElement> Read()
            {
                var data = new byte[1024];
                int n = 0;
                while (n < data.Length)
                {
                    var part = await ws.ReceiveAsync(data.AsMemory(n), token);
                    if (part.MessageType != WebSocketMessageType.Text) break;
                    n += part.Count;
                    if (part.EndOfMessage) return JsonSerializer.Deserialize<JsonElement>(data.AsSpan(0, n));
                }
                throw new InvalidDataException();
            }
            Task Send(object value) => ws.SendAsync(new ArraySegment<byte>(JsonSerializer.SerializeToUtf8Bytes(value)),
                WebSocketMessageType.Text, true, token);
            try
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                if ((await Read()).GetProperty("code").GetString() != code || Interlocked.Exchange(ref paired, 1) != 0)
                    throw new InvalidDataException("Pairing rejected");
                timeout.CancelAfter(TimeSpan.FromMinutes(5));
                await Send(new { type = "ready" });
                var source = await Read();
                var id = source.GetProperty("id").GetString()!;
                var fill = source.GetProperty("fill").GetString()!;
                var r = source.GetProperty("rect").Deserialize<int[]>()!;
                if (id is null || !Regex.IsMatch(id, @"^[0-9]+:[0-9]+$") ||
                    fill is null || !Regex.IsMatch(fill, "^#[0-9A-F]{6}$") ||
                    r is not [>= 0 and < 1280, >= 0 and < 800, > 0 and <= 1280, > 0 and <= 800] ||
                    r[0]+r[2] > 1280 || r[1]+r[3] > 800) throw new InvalidDataException("Unsupported rectangle");
                var (editor, key) = await window.Dispatcher.InvokeAsync(() =>
                {
                    if (window.Session.Edited) throw new InvalidOperationException("Use a fresh window");
                    var session = window.Session;
                    var layer = session.AddLayer("shape", new PixelRect(r[0], r[1], r[2], r[3]));
                    session.EditProperty(layer, "fillColor", fill);
                    window.Activate();
                    return (session, layer);
                });
                Console.WriteLine($"IN {id} -> {key} {string.Join(",",r)} {fill}");
                await Send(new { type = "imported", id, key });
                if ((await Read()).GetProperty("type").GetString() != "return") throw new InvalidDataException();
                var rect = await window.Dispatcher.InvokeAsync(() =>
                {
                    if (editor != window.Session || editor.Layer(key) is not { Kind: "shape" } layer)
                        throw new InvalidOperationException("Original Studio layer unavailable");
                    return new[] { layer.X, layer.Y, layer.Width, layer.Height };
                });
                await Send(new { type = "update", id, rect });
                var ack = await Read();
                if (ack.GetProperty("id").GetString() != id ||
                    !rect.SequenceEqual(ack.GetProperty("rect").Deserialize<double[]>() ?? []))
                    throw new InvalidDataException("Readback mismatch");
                Console.WriteLine($"PASS {key} -> {id} {string.Join(",",rect)}");
                await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "verified", token);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Bridge stopped: {ex.Message}");
                ws.Abort();
            }
        });
        server.StartAsync().GetAwaiter().GetResult();
        Console.WriteLine($"Studio Rectangle pairing: {code}");
        window.Show();
        window.NewProject("tlp-pro-1025m");
        app.Run();
        server.StopAsync().GetAwaiter().GetResult();
    }
}

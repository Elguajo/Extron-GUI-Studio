using Editor.Core.Model;
using System.Net.WebSockets;
using System.Text.Json;

var builder = WebApplication.CreateSlimBuilder(args);
builder.WebHost.ConfigureKestrel(options => options.Listen(System.Net.IPAddress.Loopback, 38479));
var app = builder.Build();
app.UseWebSockets();
app.MapGet("/probe", async (HttpContext context) =>
{
    if (!context.WebSockets.IsWebSocketRequest || context.Request.Host.Value != "127.0.0.1:38479")
        return Results.BadRequest();

    using var socket = await context.WebSockets.AcceptWebSocketAsync();
    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    var token = deadline.Token;

    async Task<JsonElement> Receive()
    {
        var bytes = new byte[1024];
        int used = 0;
        while (used < bytes.Length)
        {
            var part = await socket.ReceiveAsync(bytes.AsMemory(used), token);
            if (part.MessageType != WebSocketMessageType.Text) break;
            used += part.Count;
            if (part.EndOfMessage) return JsonSerializer.Deserialize<JsonElement>(bytes.AsSpan(0, used));
        }
        throw new InvalidDataException();
    }

    try
    {
        var request = await Receive();
        var x = request.GetProperty("x").GetInt32();
        var count = request.GetProperty("selected").GetInt32();
        if (request.GetProperty("type").GetString() != "button" || x is < 0 or > 500 || count < 0)
            throw new InvalidDataException();

        var doc = Document.Create(new CanvasSize(800, 480), "Probe");
        var added = doc.AddLayer("page-1", "button", new PixelRect(x, 40, 160, 48));
        var moved = added.Document.MoveLayer(added.Key, 24, 0);
        var rect = moved.Snapshot()["pages"]![0]!["layers"]![0]!["rect"]!;
        var id = Guid.NewGuid().ToString("N");
        Console.WriteLine($"Core: selected={count}, x={x} -> {rect[0]}, id={id}");
        await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { id, rect }),
            WebSocketMessageType.Text, true, token);
        var ack = await Receive();
        if (ack.GetProperty("ack").GetString() != id || ack.GetProperty("x").GetInt32() != x + 24)
            throw new InvalidDataException();
        Console.WriteLine($"PASS ack={id}");
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "verified", token);
    }
    catch (Exception e) when (e is InvalidDataException or JsonException or KeyNotFoundException
        or InvalidOperationException or FormatException or WebSocketException or OperationCanceledException)
    {
        Console.WriteLine($"Rejected: {e.GetType().Name}");
        socket.Abort();
    }
    return Results.Empty;
});
await app.RunAsync();

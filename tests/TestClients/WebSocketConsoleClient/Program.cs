using System.Net.WebSockets;
using System.Text;

var wsUrl = args.Length > 0 ? args[0] : "ws://localhost:5001/ws/enrolments";
var resourceId = args.Length > 1 ? args[1] : "4194-R1";
var token = args.Length > 2 ? args[2] : Environment.GetEnvironmentVariable("SCM_JWT_TOKEN");

using var socket = new ClientWebSocket();
if (!string.IsNullOrWhiteSpace(token))
{
    socket.Options.SetRequestHeader("Authorization", $"Bearer {token}");
}

Console.WriteLine($"Connecting to {wsUrl}...");
await socket.ConnectAsync(new Uri(wsUrl), CancellationToken.None);
Console.WriteLine("Connected! Sending subscription...");

var subscribeMsg = Encoding.UTF8.GetBytes($"{{"action":"subscribe","resourceId":"{resourceId}"}}");
await socket.SendAsync(new ArraySegment<byte>(subscribeMsg), WebSocketMessageType.Text, true, CancellationToken.None);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var buffer = new byte[4096];
try
{
    while (socket.State == WebSocketState.Open && !cts.IsCancellationRequested)
    {
        var res = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        if (res.MessageType == WebSocketMessageType.Close)
        {
            Console.WriteLine("Server closed connection.");
            break;
        }
        var msg = Encoding.UTF8.GetString(buffer, 0, res.Count);
        Console.WriteLine($"[{DateTime.UtcNow:O}] Received: {msg}");
    }
}
catch (OperationCanceledException)
{
    if (socket.State == WebSocketState.Open)
        await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Client exit", CancellationToken.None);
}

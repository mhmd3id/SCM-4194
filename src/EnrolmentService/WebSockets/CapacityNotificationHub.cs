using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace EnrolmentService.WebSockets;

public sealed record CapacityEventNotification(
    string transactionId,
    string resourceId,
    string eventType,
    int remainingCapacity,
    DateTime occurredAtUtc
);

public sealed class CapacityNotificationHub
{
    private static readonly HashSet<string> AllowedResources = new(StringComparer.OrdinalIgnoreCase)
    {
        "4194-R1", "4194-R2", "4194-R3"
    };

    private sealed class ClientSession
    {
        public required Guid SessionId { get; init; }
        public required WebSocket Socket { get; init; }
        public HashSet<string> SubscribedResources { get; } = new(StringComparer.OrdinalIgnoreCase);
        public SemaphoreSlim SendLock { get; } = new(1, 1);
    }

    private readonly ConcurrentDictionary<Guid, ClientSession> _clients = new();

    public async Task HandleConnectionAsync(HttpContext context, WebSocket socket)
    {
        var session = new ClientSession { SessionId = Guid.NewGuid(), Socket = socket };
        _clients[session.SessionId] = session;

        var buffer = new byte[4096];
        try
        {
            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), context.RequestAborted);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                    break;
                }

                var rawJson = Encoding.UTF8.GetString(buffer, 0, result.Count);
                await ProcessClientMessageAsync(session, rawJson, context.RequestAborted);
            }
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            _clients.TryRemove(session.SessionId, out _);
            session.SendLock.Dispose();
        }
    }

    private static async Task ProcessClientMessageAsync(ClientSession session, string rawJson, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            var root = doc.RootElement;

            var action = root.TryGetProperty("action", out var actionProp) ? actionProp.GetString()?.Trim() : null;
            var resourceId = root.TryGetProperty("resourceId", out var resProp) ? resProp.GetString()?.Trim().ToUpperInvariant() : null;

            if (!string.Equals(action, "subscribe", StringComparison.OrdinalIgnoreCase))
            {
                await SendJsonAsync(session, new
                {
                    type = "error",
                    message = "Invalid subscription payload: 'action' must be 'subscribe'."
                }, ct);
                return;
            }

            if (string.IsNullOrWhiteSpace(resourceId) || !AllowedResources.Contains(resourceId))
            {
                await SendJsonAsync(session, new
                {
                    type = "error",
                    message = $"Invalid resourceId '{resourceId}'. Allowed: 4194-R1, 4194-R2, 4194-R3."
                }, ct);
                return;
            }

            lock (session.SubscribedResources)
            {
                session.SubscribedResources.Add(resourceId);
            }

            await SendJsonAsync(session, new
            {
                type = "ack",
                message = $"Subscribed to resource '{resourceId}'.",
                resourceId
            }, ct);
        }
        catch (JsonException)
        {
            await SendJsonAsync(session, new
            {
                type = "error",
                message = "Malformed JSON message."
            }, ct);
        }
    }

    public async Task PublishAsync(CapacityEventNotification notification, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(new
        {
            notification.transactionId,
            notification.resourceId,
            notification.eventType,
            notification.remainingCapacity,
            notification.occurredAtUtc
        });
        var bytes = Encoding.UTF8.GetBytes(payload);

        foreach (var session in _clients.Values)
        {
            if (session.Socket.State != WebSocketState.Open)
                continue;

            bool subscribed;
            lock (session.SubscribedResources)
            {
                subscribed = session.SubscribedResources.Contains(notification.resourceId);
            }

            if (!subscribed)
                continue;

            try
            {
                await session.SendLock.WaitAsync(ct);
                try
                {
                    if (session.Socket.State == WebSocketState.Open)
                    {
                        await session.Socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
                    }
                }
                finally
                {
                    session.SendLock.Release();
                }
            }
            catch
            {
            }
        }
    }

    private static async Task SendJsonAsync(ClientSession session, object payload, CancellationToken ct)
    {
        if (session.Socket.State != WebSocketState.Open)
            return;

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));
        await session.SendLock.WaitAsync(ct);
        try
        {
            if (session.Socket.State == WebSocketState.Open)
            {
                await session.Socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, ct);
            }
        }
        finally
        {
            session.SendLock.Release();
        }
    }
}

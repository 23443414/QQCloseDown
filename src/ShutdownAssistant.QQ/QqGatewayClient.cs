using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace ShutdownAssistant.QQ;

public sealed class QqGatewayClient(HttpClient http, ILogger<QqGatewayClient> log)
{
    public async Task RunAsync(
        QqOptions options,
        Func<QqInboundMessage, CancellationToken, Task> onMessage,
        CancellationToken ct)
    {
        var tokenClient = new QqTokenClient(http);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var token = await tokenClient.GetAccessTokenAsync(options, ct);
                var gatewayUrl = await GetGatewayUrlAsync(token, ct);
                using var socket = new ClientWebSocket();
                await socket.ConnectAsync(new Uri(gatewayUrl), ct);
                log.LogInformation("QQ gateway connected");
                await ReceiveLoopAsync(socket, token, onMessage, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "QQ gateway disconnected; retry in 5s");
                await Task.Delay(TimeSpan.FromSeconds(5), ct);
            }
        }
    }

    private async Task<string> GetGatewayUrlAsync(string token, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "https://api.sgroup.qq.com/gateway");
        req.Headers.Authorization = new AuthenticationHeaderValue("QQBot", token);
        using var resp = await http.SendAsync(req, ct);
        resp.EnsureSuccessStatusCode();
        await using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
        return doc.RootElement.GetProperty("url").GetString()
               ?? throw new InvalidOperationException("gateway url missing");
    }

    private async Task ReceiveLoopAsync(
        ClientWebSocket socket,
        string accessToken,
        Func<QqInboundMessage, CancellationToken, Task> onMessage,
        CancellationToken ct)
    {
        var buffer = new byte[64 * 1024];
        int? lastSeq = null;
        CancellationTokenSource? heartbeatCts = null;

        while (socket.State == WebSocketState.Open && !ct.IsCancellationRequested)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close)
                break;

            var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var op = root.GetProperty("op").GetInt32();
            if (root.TryGetProperty("s", out var seqEl) && seqEl.ValueKind == JsonValueKind.Number)
                lastSeq = seqEl.GetInt32();

            switch (op)
            {
                case 10:
                    heartbeatCts?.Cancel();
                    heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    var interval = root.GetProperty("d").GetProperty("heartbeat_interval").GetInt32();
                    _ = HeartbeatLoopAsync(socket, () => lastSeq, interval, heartbeatCts.Token);
                    await SendIdentifyAsync(socket, accessToken, ct);
                    break;
                case 0:
                    var t = root.GetProperty("t").GetString();
                    if (t == "C2C_MESSAGE_CREATE" &&
                        QqInboundMessage.TryParse(root.GetProperty("d"), out var msg) &&
                        msg is not null)
                    {
                        await onMessage(msg, ct);
                    }
                    break;
            }
        }

        heartbeatCts?.Cancel();
    }

    private static async Task SendIdentifyAsync(ClientWebSocket socket, string accessToken, CancellationToken ct)
    {
        var json =
            "{\"op\":2,\"d\":{\"token\":\"QQBot " + accessToken +
            "\",\"intents\":33554432,\"shard\":[0,1],\"properties\":{\"$os\":\"windows\",\"$browser\":\"shutdown-assistant\",\"$device\":\"shutdown-assistant\"}}}";
        var bytes = Encoding.UTF8.GetBytes(json);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
    }

    private static async Task HeartbeatLoopAsync(
        ClientWebSocket socket,
        Func<int?> seq,
        int intervalMs,
        CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                var s = seq();
                var json = s is null ? "{\"op\":1,\"d\":null}" : "{\"op\":1,\"d\":" + s.Value + "}";
                await socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, ct);
                await Task.Delay(intervalMs, ct);
            }
        }
        catch (OperationCanceledException)
        {
            // expected on reconnect/shutdown
        }
    }
}

public sealed record QqInboundMessage(
    string MessageId,
    string AuthorOpenId,
    string Content,
    DateTimeOffset Timestamp)
{
    public static bool TryParse(JsonElement d, out QqInboundMessage? message)
    {
        message = null;
        var id = d.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
        var content = d.TryGetProperty("content", out var cEl) ? cEl.GetString() : null;
        var openId = d.TryGetProperty("author", out var author) && author.TryGetProperty("user_openid", out var oid)
            ? oid.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(content) || string.IsNullOrWhiteSpace(openId))
            return false;

        var ts = DateTimeOffset.UtcNow;
        if (d.TryGetProperty("timestamp", out var tsEl) &&
            tsEl.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(tsEl.GetString(), out var parsed))
        {
            ts = parsed;
        }

        message = new QqInboundMessage(id!, openId!, content!.Trim(), ts);
        return true;
    }
}

using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;

namespace ShutdownAssistant.QQ;

[SupportedOSPlatform("windows")]
public sealed class QqAccessModule(
    IHttpClientFactory httpClientFactory,
    ILoggerFactory loggerFactory,
    ILogger<QqAccessModule> log)
{
    private Func<QqInboundMessage, CancellationToken, Task<string?>>? _handler;

    public void SetHandler(Func<QqInboundMessage, CancellationToken, Task<string?>> handler)
        => _handler = handler;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var options = QqConfigStore.Load();
        if (!options.IsConfigured)
        {
            log.LogInformation("QQ access not configured; module idle.");
            return Task.CompletedTask;
        }

        if (_handler is null)
        {
            log.LogWarning("QQ configured but handler missing.");
            return Task.CompletedTask;
        }

        _ = Task.Run(() => RunSafeAsync(options, cancellationToken), cancellationToken);
        return Task.CompletedTask;
    }

    private async Task RunSafeAsync(QqOptions options, CancellationToken ct)
    {
        var http = httpClientFactory.CreateClient(nameof(QqAccessModule));
        var gateway = new QqGatewayClient(http, loggerFactory.CreateLogger<QqGatewayClient>());
        var reply = new QqReplyClient(http, loggerFactory.CreateLogger<QqReplyClient>());
        var tokenClient = new QqTokenClient(http);

        await gateway.RunAsync(options, async (msg, token) =>
        {
            var responseText = _handler is null ? null : await _handler(msg, token);
            if (string.IsNullOrWhiteSpace(responseText))
                return;
            try
            {
                var accessToken = await tokenClient.GetAccessTokenAsync(options, token);
                await reply.SendC2CTextAsync(accessToken, msg.AuthorOpenId, responseText, token);
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Failed to reply to QQ message {Id}", msg.MessageId);
            }
        }, ct);
    }
}

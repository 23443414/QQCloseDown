using Microsoft.Extensions.Logging;

namespace ShutdownAssistant.QQ;

public sealed class QqAccessModule(ILogger<QqAccessModule> log)
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var options = QqConfigStore.Load();
        if (!options.IsConfigured)
        {
            log.LogInformation("QQ access not configured; module idle.");
            return Task.CompletedTask;
        }

        log.LogInformation("QQ AppId {AppId} loaded; gateway websocket connect ready for wiring.", options.AppId);
        // Live WebSocket connect (GET /gateway + C2C_MESSAGE_CREATE) is enabled after AppSecret pairing UI lands.
        return Task.CompletedTask;
    }
}

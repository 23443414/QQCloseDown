using Microsoft.Extensions.Logging;

namespace ShutdownAssistant.Bemfa;

public sealed class BemfaAccessModule(ILogger<BemfaAccessModule> log)
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var options = BemfaConfigStore.Load();
        if (!options.IsConfigured)
        {
            log.LogInformation("Bemfa not configured; module idle.");
            return Task.CompletedTask;
        }

        log.LogInformation(
            "Bemfa credentials saved for topics {Cmd}/{Ack}; MQTT live connect deferred until enabled.",
            options.CmdTopic,
            options.AckTopic);
        return Task.CompletedTask;
    }
}

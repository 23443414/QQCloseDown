using ShutdownAssistant.Bemfa;
using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Service;

public sealed class AccessModulesHostedService(
    QqAccessModule qq,
    BemfaAccessModule bemfa,
    QqCommandProcessor qqCommands,
    BemfaCommandProcessor bemfaCommands,
    ILogger<AccessModulesHostedService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            qq.SetHandler((msg, _) => Task.FromResult(qqCommands.Handle(msg)));
            bemfa.SetHandler((messageId, text, _) =>
                Task.FromResult(bemfaCommands.Handle(messageId, text)));

            await qq.StartAsync(stoppingToken);
            await bemfa.StartAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Access module startup failed");
        }

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
    }
}

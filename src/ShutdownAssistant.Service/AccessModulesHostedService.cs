using ShutdownAssistant.Bemfa;
using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Service;

public sealed class AccessModulesHostedService(
    QqAccessModule qq,
    BemfaAccessModule bemfa,
    ILogger<AccessModulesHostedService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await qq.StartAsync(stoppingToken);
            await bemfa.StartAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Access module startup failed");
        }

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
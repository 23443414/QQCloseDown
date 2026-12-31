using ShutdownAssistant.Ipc;

namespace ShutdownAssistant.Service;

public sealed class PipeHostedService(RequestHandler handler, ILogger<PipeHostedService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var server = new IpcServer((req, _) => Task.FromResult(handler.Handle(req)));
        log.LogInformation("IPC pipe listening on {Pipe}", PipeNames.Default);
        await server.RunAsync(stoppingToken);
    }
}

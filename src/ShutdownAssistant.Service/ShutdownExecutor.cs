using System.Diagnostics;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Service;

public interface IShutdownExecutor
{
    Task ExecuteAsync(Plan plan, CancellationToken ct);
}

public sealed class ShutdownExecutor(ILogger<ShutdownExecutor> log) : IShutdownExecutor
{
    public Task ExecuteAsync(Plan plan, CancellationToken ct)
    {
        if (plan.Simulation)
        {
            log.LogInformation("SIMULATION shutdown task {Code} at {At}", plan.TaskCode, DateTimeOffset.Now);
            return Task.CompletedTask;
        }

        var psi = new ProcessStartInfo
        {
            FileName = "shutdown.exe",
            Arguments = "/s /t 0",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        Process.Start(psi);
        log.LogInformation("Submitted shutdown.exe for {Code}", plan.TaskCode);
        return Task.CompletedTask;
    }
}

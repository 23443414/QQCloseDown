using ShutdownAssistant.Contracts;
using ShutdownAssistant.Data;
using ShutdownAssistant.Data.Repositories;

namespace ShutdownAssistant.Service;

public sealed class MaintenanceMode(PlanQuery plans, PlanRepository planRepo, ILogger<MaintenanceMode> log)
{
    public bool IsActive { get; private set; }

    public bool TryEnter(out string? reason)
    {
        var active = plans.GetActive();
        if (active is { Status: PlanStatus.Countdown or PlanStatus.Submitted })
        {
            reason = "COUNTDOWN_OR_SUBMITTED";
            return false;
        }

        if (active is { Status: PlanStatus.PendingConfirm })
        {
            planRepo.UpdateStatus(active.TaskCode, PlanStatus.Voided);
        }

        var dataDir = DbPath.GetDirectory();
        var backupDir = Path.Combine(dataDir, "backups");
        Directory.CreateDirectory(backupDir);
        var dbFile = DbPath.GetDbFile();
        if (File.Exists(dbFile))
        {
            var stamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss");
            File.Copy(dbFile, Path.Combine(backupDir, $"app-{stamp}.db"), overwrite: true);
        }

        IsActive = true;
        reason = null;
        log.LogWarning("Entered maintenance mode");
        return true;
    }

    public void Exit()
    {
        IsActive = false;
        log.LogInformation("Left maintenance mode");
    }
}

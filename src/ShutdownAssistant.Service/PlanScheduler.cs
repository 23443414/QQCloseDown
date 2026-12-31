using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Core.Security;
using ShutdownAssistant.Data.Repositories;

namespace ShutdownAssistant.Service;

public sealed class PlanScheduler(
    PlanQuery planQuery,
    PlanRepository plans,
    DeviceRepository devices,
    PlanStateMachine stateMachine,
    IShutdownExecutor executor,
    SharedConsentGate consent,
    AuditRepository audit,
    MaintenanceMode maintenance,
    ILogger<PlanScheduler> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResumeAfterStartAsync();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!maintenance.IsActive)
                    Tick(DateTimeOffset.Now);
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Scheduler tick failed");
            }

            await Task.Delay(TimeSpan.FromSeconds(1), stoppingToken);
        }
    }

    private Task ResumeAfterStartAsync()
    {
        var now = DateTimeOffset.Now;
        foreach (var plan in planQuery.GetSchedulable())
        {
            var resume = stateMachine.TryResumeAfterWake(plan, now);
            if (!resume.Ok)
            {
                plans.UpdateStatus(plan.TaskCode, plan.Status);
                audit.Write("wake_miss", $"{plan.TaskCode}:{resume.ErrorCode}");
                log.LogInformation("Voided plan {Code} after wake: {Reason}", plan.TaskCode, resume.ErrorCode);
            }
        }

        return Task.CompletedTask;
    }

    private void Tick(DateTimeOffset now)
    {
        foreach (var plan in planQuery.GetSchedulable())
        {
            if (plan.ExecuteAt is null)
                continue;

            if (plan.Status == PlanStatus.Scheduled && now >= plan.ExecuteAt.Value - PlanStateMachine.CountdownLead)
            {
                var entered = stateMachine.EnterCountdown(plan, now);
                if (entered.Ok)
                {
                    plans.UpdateStatus(plan.TaskCode, plan.Status);
                    audit.Write("countdown", plan.TaskCode);
                }
            }

            if (plan.Status == PlanStatus.Countdown && now >= plan.ExecuteAt.Value)
            {
                if (devices.IsSharedProtection(RequestHandler.DefaultDeviceId) && !consent.IsGranted(now))
                {
                    if (now - plan.ExecuteAt.Value > TimeSpan.FromMinutes(2))
                    {
                        plans.UpdateStatus(plan.TaskCode, PlanStatus.Voided);
                        audit.Write("shared_skip", plan.TaskCode);
                        log.LogWarning("Skipped shutdown {Code}: shared protection without consent", plan.TaskCode);
                    }
                    continue;
                }

                var submitted = stateMachine.Submit(plan, now);
                if (!submitted.Ok)
                    continue;

                plans.UpdateStatus(plan.TaskCode, plan.Status);
                audit.Write("submit", $"{plan.TaskCode};sim={plan.Simulation}");
                _ = executor.ExecuteAsync(plan, CancellationToken.None);

                if (plan.Mode == PlanMode.Recurring && plan.ExecuteAt is { } at)
                {
                    var next = Plan.CreatePending(
                        TaskCodeGenerator.Next(),
                        PlanMode.Recurring,
                        at.AddDays(1),
                        plan.Simulation,
                        now);
                    stateMachine.Confirm(next, now);
                    if (plans.TryInsertActive(next, "recurring", "local", out _))
                        audit.Write("recurring_next", $"{next.TaskCode}@{next.ExecuteAt:o}");
                }
            }
        }
    }
}

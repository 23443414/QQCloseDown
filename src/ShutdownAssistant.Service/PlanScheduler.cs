using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Data.Repositories;

namespace ShutdownAssistant.Service;

public sealed class PlanScheduler(
    PlanQuery planQuery,
    PlanRepository plans,
    PlanStateMachine stateMachine,
    IShutdownExecutor executor,
    ILogger<PlanScheduler> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await ResumeAfterStartAsync();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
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
                    plans.UpdateStatus(plan.TaskCode, plan.Status);
            }

            if (plan.Status == PlanStatus.Countdown && now >= plan.ExecuteAt.Value)
            {
                var submitted = stateMachine.Submit(plan, now);
                if (!submitted.Ok)
                    continue;

                plans.UpdateStatus(plan.TaskCode, plan.Status);
                _ = executor.ExecuteAsync(plan, CancellationToken.None);
            }
        }
    }
}

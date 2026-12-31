using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Core.Plans;

public sealed class PlanStateMachine
{
    public static readonly TimeSpan ConfirmWindow = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan CountdownLead = TimeSpan.FromSeconds(30);

    public PlanTransitionResult Confirm(Plan plan, DateTimeOffset now)
    {
        if (plan.Status != PlanStatus.PendingConfirm)
            return new(false, "INVALID_STATE");

        if (now - plan.CreatedAt > ConfirmWindow)
        {
            plan.SetStatus(PlanStatus.Voided);
            return new(false, "CONFIRM_TIMEOUT");
        }

        plan.SetStatus(PlanStatus.Scheduled);
        return new(true);
    }

    public PlanTransitionResult EnterCountdown(Plan plan, DateTimeOffset now)
    {
        if (plan.Status != PlanStatus.Scheduled || plan.ExecuteAt is null)
            return new(false, "INVALID_STATE");

        if (now < plan.ExecuteAt.Value - CountdownLead)
            return new(false, "TOO_EARLY");

        plan.SetStatus(PlanStatus.Countdown);
        return new(true);
    }

    public PlanTransitionResult Cancel(Plan plan, DateTimeOffset now)
    {
        _ = now;
        if (plan.Status is PlanStatus.Scheduled or PlanStatus.Countdown or PlanStatus.PendingConfirm)
        {
            plan.SetStatus(PlanStatus.Cancelled);
            return new(true);
        }

        return new(false, "INVALID_STATE");
    }

    public PlanTransitionResult Submit(Plan plan, DateTimeOffset now)
    {
        _ = now;
        if (plan.Status != PlanStatus.Countdown)
            return new(false, "INVALID_STATE");

        plan.SetStatus(PlanStatus.Submitted);
        return new(true, ShouldExecute: true);
    }

    public PlanTransitionResult TryResumeAfterWake(Plan plan, DateTimeOffset now)
    {
        if (plan.Status is not (PlanStatus.Scheduled or PlanStatus.Countdown))
            return new(false, "INVALID_STATE");

        if (plan.ExecuteAt is null || now >= plan.ExecuteAt.Value)
        {
            plan.SetStatus(PlanStatus.Voided);
            return new(false, "MISSED", ShouldExecute: false);
        }

        if (now > plan.ExecuteAt.Value - CountdownLead)
        {
            plan.SetStatus(PlanStatus.Voided);
            return new(false, "MISSED_LEAD", ShouldExecute: false);
        }

        return new(true);
    }
}

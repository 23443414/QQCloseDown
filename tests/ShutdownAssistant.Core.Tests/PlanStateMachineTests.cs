using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;

namespace ShutdownAssistant.Core.Tests;

public class PlanStateMachineTests
{
    private static readonly DateTimeOffset T0 =
        new(2026, 12, 31, 12, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void Confirm_within_window_moves_to_scheduled()
    {
        var plan = Plan.CreatePending("A72F", PlanMode.Absolute, T0.AddHours(1), simulation: true, createdAt: T0);
        var sm = new PlanStateMachine();
        var result = sm.Confirm(plan, T0.AddSeconds(30));
        Assert.True(result.Ok);
        Assert.Equal(PlanStatus.Scheduled, plan.Status);
    }

    [Fact]
    public void Confirm_after_60s_voids()
    {
        var plan = Plan.CreatePending("A72F", PlanMode.Immediate, T0.AddSeconds(30), true, T0);
        var sm = new PlanStateMachine();
        var result = sm.Confirm(plan, T0.AddSeconds(61));
        Assert.False(result.Ok);
        Assert.Equal(PlanStatus.Voided, plan.Status);
    }

    [Fact]
    public void Cancel_beats_submit_on_countdown()
    {
        var plan = Plan.CreatePending("B1C2", PlanMode.Absolute, T0.AddMinutes(10), true, T0);
        var sm = new PlanStateMachine();
        sm.Confirm(plan, T0);
        sm.EnterCountdown(plan, plan.ExecuteAt!.Value.AddSeconds(-30));
        Assert.True(sm.Cancel(plan, plan.ExecuteAt.Value.AddSeconds(-5)).Ok);
        Assert.False(sm.Submit(plan, plan.ExecuteAt.Value).Ok);
        Assert.Equal(PlanStatus.Cancelled, plan.Status);
    }

    [Fact]
    public void Missed_after_wake_is_voided_not_submitted()
    {
        var plan = Plan.CreatePending("C3D4", PlanMode.Absolute, T0.AddMinutes(5), true, T0);
        var sm = new PlanStateMachine();
        sm.Confirm(plan, T0);
        var resume = sm.TryResumeAfterWake(plan, T0.AddMinutes(10));
        Assert.False(resume.ShouldExecute);
        Assert.Equal(PlanStatus.Voided, plan.Status);
    }
}

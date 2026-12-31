using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Core.Security;
using ShutdownAssistant.Data.Repositories;
using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Service;

public sealed class RequestHandler(
    PlanRepository plans,
    PlanQuery planQuery,
    DeviceRepository devices,
    MemberRepository members,
    PlanStateMachine stateMachine,
    PairingSession pairing,
    MaintenanceMode maintenance,
    ILogger<RequestHandler> log)
{
    public const string DefaultDeviceId = "local-device";

    public IpcResponse Handle(IpcRequest request)
    {
        try
        {
            if (maintenance.IsActive && request.Action is not FixedAction.EnterMaintenance and not FixedAction.QueryStatus)
                return Fail(request, "MAINTENANCE", "Service is in maintenance mode.");

            return request.Action switch
            {
                FixedAction.ScheduleImmediate => ScheduleImmediate(request),
                FixedAction.ScheduleDelay => ScheduleDelay(request),
                FixedAction.ScheduleAbsolute => ScheduleAbsolute(request),
                FixedAction.Cancel => Cancel(request),
                FixedAction.QueryStatus => QueryStatus(request),
                FixedAction.ConfirmPending => Confirm(request),
                FixedAction.SetSimulationMode => SetSimulation(request, simulation: true),
                FixedAction.EnableRealShutdown => SetSimulation(request, simulation: false),
                FixedAction.BeginPairing => BeginPairing(request),
                FixedAction.ListMembers => ListMembers(request),
                FixedAction.EnterMaintenance => EnterMaintenance(request),
                _ => Fail(request, "UNKNOWN_ACTION", "Unsupported action.")
            };
        }
        catch (Exception ex)
        {
            log.LogError(ex, "IPC handler failed");
            return Fail(request, "INTERNAL", ex.Message);
        }
    }

    private IpcResponse ScheduleImmediate(IpcRequest request)
    {
        var now = DateTimeOffset.Now;
        return InsertPlan(request, PlanMode.Immediate, now.AddSeconds(30), now);
    }

    private IpcResponse ScheduleDelay(IpcRequest request)
    {
        if (request.DelayMinutes is null or < 1 or > 1440)
            return Fail(request, "INVALID_DELAY", "Delay must be 1-1440 minutes.");

        var now = DateTimeOffset.Now;
        return InsertPlan(request, PlanMode.DelayMinutes, now.AddMinutes(request.DelayMinutes.Value), now);
    }

    private IpcResponse ScheduleAbsolute(IpcRequest request)
    {
        if (request.ExecuteAt is null)
            return Fail(request, "INVALID_TIME", "ExecuteAt required.");

        var now = DateTimeOffset.Now;
        if (request.ExecuteAt.Value - now < TimeSpan.FromMinutes(1))
            return Fail(request, "TOO_SOON", "Target must be at least 1 minute away.");

        return InsertPlan(request, PlanMode.Absolute, request.ExecuteAt, now);
    }

    private IpcResponse InsertPlan(IpcRequest request, PlanMode mode, DateTimeOffset? executeAt, DateTimeOffset now)
    {
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        var simulation = devices.IsSimulation(DefaultDeviceId);
        var code = string.IsNullOrWhiteSpace(request.TaskCode) ? TaskCodeGenerator.Next() : request.TaskCode!;
        var plan = Plan.CreatePending(code, mode, executeAt, simulation, now);
        // Local scheduling auto-confirms (no remote TOTP).
        stateMachine.Confirm(plan, now);

        if (!plans.TryInsertActive(plan, "local", request.OperatorId ?? "local", out var error))
            return Fail(request, error ?? "CONFLICT", "An active plan already exists.");

        return Ok(request, plan);
    }

    private IpcResponse Cancel(IpcRequest request)
    {
        var plan = planQuery.GetActive();
        if (plan is null)
            return Fail(request, "NO_PLAN", "No active plan.");

        if (!string.IsNullOrWhiteSpace(request.TaskCode) &&
            !string.Equals(request.TaskCode, plan.TaskCode, StringComparison.OrdinalIgnoreCase))
            return Fail(request, "TASK_MISMATCH", "Task code does not match active plan.");

        var result = stateMachine.Cancel(plan, DateTimeOffset.Now);
        if (!result.Ok)
            return Fail(request, result.ErrorCode ?? "INVALID_STATE", "Cannot cancel.");

        plans.UpdateStatus(plan.TaskCode, plan.Status);
        return Ok(request, plan);
    }

    private IpcResponse Confirm(IpcRequest request)
    {
        var plan = planQuery.GetActive();
        if (plan is null)
            return Fail(request, "NO_PLAN", "No pending plan.");

        var result = stateMachine.Confirm(plan, DateTimeOffset.Now);
        if (!result.Ok)
        {
            plans.UpdateStatus(plan.TaskCode, plan.Status);
            return Fail(request, result.ErrorCode ?? "CONFIRM_FAILED", "Confirm failed.");
        }

        plans.UpdateStatus(plan.TaskCode, plan.Status);
        return Ok(request, plan);
    }

    private IpcResponse QueryStatus(IpcRequest request)
    {
        var plan = planQuery.GetActive();
        return new IpcResponse(request.RequestId, true, null, plan is null ? "idle" : "active", Snapshot(plan));
    }

    private IpcResponse SetSimulation(IpcRequest request, bool simulation)
    {
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetSimulation(DefaultDeviceId, simulation);
        return new IpcResponse(request.RequestId, true, null, simulation ? "simulation" : "real", null);
    }

    private IpcResponse BeginPairing(IpcRequest request)
    {
        var code = pairing.Begin(TimeSpan.FromMinutes(2));
        return new IpcResponse(request.RequestId, true, null, code, null);
    }

    private IpcResponse ListMembers(IpcRequest request)
    {
        var list = members.List();
        var text = list.Count == 0
            ? "暂无成员"
            : string.Join("; ", list.Select(m => $"{m.SubjectId}:{m.Role}"));
        return new IpcResponse(request.RequestId, true, null, text, null);
    }

    private IpcResponse EnterMaintenance(IpcRequest request)
    {
        if (!maintenance.TryEnter(out var reason))
            return Fail(request, reason ?? "MAINTENANCE_BLOCKED", "Cannot enter maintenance now.");
        return new IpcResponse(request.RequestId, true, null, "maintenance", null);
    }

    private static PlanSnapshot? Snapshot(Plan? plan) =>
        plan is null
            ? null
            : new PlanSnapshot(plan.TaskCode, plan.Status, plan.Mode, plan.ExecuteAt, plan.Simulation);

    private static IpcResponse Ok(IpcRequest request, Plan plan) =>
        new(request.RequestId, true, null, null, Snapshot(plan));

    private static IpcResponse Fail(IpcRequest request, string code, string message) =>
        new(request.RequestId, false, code, message, null);
}

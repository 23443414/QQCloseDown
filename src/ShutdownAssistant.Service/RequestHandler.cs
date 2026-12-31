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
    SharedConsentGate consent,
    AuditRepository audit,
    ILogger<RequestHandler> log)
{
    public const string DefaultDeviceId = "local-device";

    public IpcResponse Handle(IpcRequest request)
    {
        try
        {
            if (maintenance.IsActive &&
                request.Action is not FixedAction.EnterMaintenance
                    and not FixedAction.ExitMaintenance
                    and not FixedAction.QueryStatus
                    and not FixedAction.QueryAudit)
            {
                return Fail(request, "MAINTENANCE", "Service is in maintenance mode.");
            }

            return request.Action switch
            {
                FixedAction.ScheduleImmediate => ScheduleImmediate(request),
                FixedAction.ScheduleDelay => ScheduleDelay(request),
                FixedAction.ScheduleAbsolute => ScheduleAbsolute(request),
                FixedAction.ScheduleRecurringDaily => ScheduleRecurring(request),
                FixedAction.Cancel => Cancel(request),
                FixedAction.QueryStatus => QueryStatus(request),
                FixedAction.ConfirmPending => Confirm(request),
                FixedAction.SetSimulationMode => SetSimulation(request, simulation: true),
                FixedAction.EnableRealShutdown => SetSimulation(request, simulation: false),
                FixedAction.BeginPairing => BeginPairing(request),
                FixedAction.ListMembers => ListMembers(request),
                FixedAction.EnterMaintenance => EnterMaintenance(request),
                FixedAction.ExitMaintenance => ExitMaintenance(request),
                FixedAction.SetSharedProtection => SetSharedProtection(request),
                FixedAction.ResetOwnership => ResetOwnership(request),
                FixedAction.RevokeMember => RevokeMember(request),
                FixedAction.SetMemberRole => SetMemberRole(request),
                FixedAction.SetDeviceName => SetDeviceName(request),
                FixedAction.QueryAudit => QueryAudit(request),
                FixedAction.SetAccessKind => SetAccessKind(request),
                _ => Fail(request, "UNKNOWN_ACTION", "Unsupported action.")
            };
        }
        catch (Exception ex)
        {
            log.LogError(ex, "IPC handler failed");
            return Fail(request, "INTERNAL", ex.Message);
        }
    }

    private IpcResponse GrantSharedConsent(IpcRequest request)
    {
        consent.Grant(TimeSpan.FromMinutes(2));
        audit.Write("shared_consent", request.OperatorId ?? "local");
        return new IpcResponse(request.RequestId, true, null, "consent-granted", null);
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

    private IpcResponse ScheduleRecurring(IpcRequest request)
    {
        if (request.ExecuteAt is null)
            return Fail(request, "INVALID_TIME", "Daily time required in ExecuteAt.");
        var now = DateTimeOffset.Now;
        var executeAt = request.ExecuteAt.Value;
        if (executeAt <= now)
            executeAt = executeAt.AddDays(1);
        return InsertPlan(request, PlanMode.Recurring, executeAt, now);
    }

    private IpcResponse InsertPlan(IpcRequest request, PlanMode mode, DateTimeOffset? executeAt, DateTimeOffset now)
    {
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        var simulation = devices.IsSimulation(DefaultDeviceId);
        var code = string.IsNullOrWhiteSpace(request.TaskCode) ? TaskCodeGenerator.Next() : request.TaskCode!;
        var plan = Plan.CreatePending(code, mode, executeAt, simulation, now);
        stateMachine.Confirm(plan, now);

        if (!plans.TryInsertActive(plan, "local", request.OperatorId ?? "local", out var error))
            return Fail(request, error ?? "CONFLICT", "An active plan already exists.");

        audit.Write("schedule", $"{mode} {code} at {executeAt:o} sim={simulation}");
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
        audit.Write("cancel", plan.TaskCode);
        return Ok(request, plan);
    }

    private IpcResponse Confirm(IpcRequest request)
    {
        if (string.Equals(request.Payload, "shared-consent", StringComparison.OrdinalIgnoreCase))
            return GrantSharedConsent(request);

        var plan = planQuery.GetActive();
        if (plan is null)
            return Fail(request, "NO_PLAN", "No pending plan.");

        var result = stateMachine.Confirm(plan, DateTimeOffset.Now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        if (!result.Ok)
            return Fail(request, result.ErrorCode ?? "CONFIRM_FAILED", "Confirm failed.");

        audit.Write("confirm", plan.TaskCode);
        return Ok(request, plan);
    }

    private IpcResponse QueryStatus(IpcRequest request)
    {
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        var plan = planQuery.GetActive();
        var name = devices.GetDisplayName(DefaultDeviceId) ?? "本机";
        var sim = devices.IsSimulation(DefaultDeviceId);
        var share = devices.IsSharedProtection(DefaultDeviceId);
        var access = devices.GetAccessKind(DefaultDeviceId);
        var meta = $"{name}; sim={sim}; share={share}; access={access}; maint={maintenance.IsActive}";
        return new IpcResponse(request.RequestId, true, null, meta, Snapshot(plan));
    }

    private IpcResponse SetSimulation(IpcRequest request, bool simulation)
    {
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetSimulation(DefaultDeviceId, simulation);
        audit.Write(simulation ? "simulation_on" : "real_shutdown_on", request.OperatorId ?? "local");
        return new IpcResponse(request.RequestId, true, null, simulation ? "simulation" : "real", null);
    }

    private IpcResponse BeginPairing(IpcRequest request)
    {
        var code = pairing.Begin(TimeSpan.FromMinutes(2));
        audit.Write("pairing_begin", "code-issued");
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
        audit.Write("maintenance_enter", request.OperatorId ?? "local");
        return new IpcResponse(request.RequestId, true, null, "maintenance", null);
    }

    private IpcResponse ExitMaintenance(IpcRequest request)
    {
        maintenance.Exit();
        audit.Write("maintenance_exit", request.OperatorId ?? "local");
        return new IpcResponse(request.RequestId, true, null, "ready", null);
    }

    private IpcResponse SetSharedProtection(IpcRequest request)
    {
        var enabled = string.Equals(request.Payload, "1", StringComparison.Ordinal) ||
                      string.Equals(request.Payload, "true", StringComparison.OrdinalIgnoreCase);
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetSharedProtection(DefaultDeviceId, enabled);
        audit.Write("shared_protection", enabled.ToString());
        return new IpcResponse(request.RequestId, true, null, enabled ? "on" : "off", null);
    }

    private IpcResponse ResetOwnership(IpcRequest request)
    {
        foreach (var m in members.List())
            members.Delete(m.SubjectId);
        var active = planQuery.GetActive();
        if (active is not null)
        {
            stateMachine.Cancel(active, DateTimeOffset.Now);
            plans.UpdateStatus(active.TaskCode, PlanStatus.Cancelled);
        }
        devices.SetAccessKind(DefaultDeviceId, AccessKind.None);
        devices.SetSimulation(DefaultDeviceId, true);
        devices.SetSharedProtection(DefaultDeviceId, false);
        devices.SetDisplayName(DefaultDeviceId, "本机");
        audit.Write("reset_ownership", request.OperatorId ?? "local");
        return new IpcResponse(request.RequestId, true, null, "reset", null);
    }

    private IpcResponse RevokeMember(IpcRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Payload))
            return Fail(request, "INVALID", "Member subject required in Payload.");
        members.Delete(request.Payload);
        audit.Write("revoke_member", request.Payload);
        return new IpcResponse(request.RequestId, true, null, "revoked", null);
    }

    private IpcResponse SetMemberRole(IpcRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Payload) || request.DelayMinutes is null)
            return Fail(request, "INVALID", "Payload=subjectId, DelayMinutes=role enum.");
        if (!Enum.IsDefined(typeof(MemberRole), request.DelayMinutes.Value))
            return Fail(request, "INVALID_ROLE", "Unknown role.");
        var secret = members.GetTotpSecretProtected(request.Payload);
        members.Upsert(request.Payload, (MemberRole)request.DelayMinutes.Value, secret, null);
        audit.Write("set_role", $"{request.Payload}:{(MemberRole)request.DelayMinutes.Value}");
        return new IpcResponse(request.RequestId, true, null, "updated", null);
    }

    private IpcResponse SetDeviceName(IpcRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Payload))
            return Fail(request, "INVALID", "Display name required.");
        devices.SetDisplayName(DefaultDeviceId, request.Payload.Trim());
        audit.Write("rename", request.Payload.Trim());
        return new IpcResponse(request.RequestId, true, null, request.Payload.Trim(), null);
    }

    private IpcResponse QueryAudit(IpcRequest request)
    {
        var lines = audit.Recent(40);
        return new IpcResponse(request.RequestId, true, null, string.Join('\n', lines), null);
    }

    private IpcResponse SetAccessKind(IpcRequest request)
    {
        if (!Enum.TryParse<AccessKind>(request.Payload, true, out var kind))
            return Fail(request, "INVALID", "Payload must be None/Qq/Bemfa.");
        devices.EnsureDevice(DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetAccessKind(DefaultDeviceId, kind);
        audit.Write("access_kind", kind.ToString());
        return new IpcResponse(request.RequestId, true, null, kind.ToString(), null);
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

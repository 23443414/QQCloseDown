namespace ShutdownAssistant.Contracts;

public sealed record IpcRequest(
    string RequestId,
    FixedAction Action,
    string? TaskCode,
    int? DelayMinutes,
    DateTimeOffset? ExecuteAt,
    string? TotpCode,
    string? OperatorId,
    string? Payload = null);

public sealed record PlanSnapshot(
    string TaskCode,
    PlanStatus Status,
    PlanMode Mode,
    DateTimeOffset? ExecuteAt,
    bool Simulation);

public sealed record IpcResponse(
    string RequestId,
    bool Ok,
    string? ErrorCode,
    string? Message,
    PlanSnapshot? Plan);

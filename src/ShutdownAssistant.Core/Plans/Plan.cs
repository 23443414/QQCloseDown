using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Core.Plans;

public sealed class Plan
{
    public string TaskCode { get; }
    public PlanMode Mode { get; }
    public DateTimeOffset? ExecuteAt { get; private set; }
    public bool Simulation { get; }
    public DateTimeOffset CreatedAt { get; }
    public PlanStatus Status { get; private set; }

    private Plan(
        string taskCode,
        PlanMode mode,
        DateTimeOffset? executeAt,
        bool simulation,
        DateTimeOffset createdAt,
        PlanStatus status)
    {
        TaskCode = taskCode;
        Mode = mode;
        ExecuteAt = executeAt;
        Simulation = simulation;
        CreatedAt = createdAt;
        Status = status;
    }

    public static Plan CreatePending(
        string taskCode,
        PlanMode mode,
        DateTimeOffset? executeAt,
        bool simulation,
        DateTimeOffset createdAt)
        => new(taskCode, mode, executeAt, simulation, createdAt, PlanStatus.PendingConfirm);

    internal void SetStatus(PlanStatus status) => Status = status;

    internal void SetExecuteAt(DateTimeOffset executeAt) => ExecuteAt = executeAt;

    public static Plan Restore(
        string taskCode,
        PlanMode mode,
        DateTimeOffset? executeAt,
        bool simulation,
        DateTimeOffset createdAt,
        PlanStatus status)
    {
        var plan = new Plan(taskCode, mode, executeAt, simulation, createdAt, status);
        return plan;
    }
}

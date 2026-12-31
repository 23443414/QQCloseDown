namespace ShutdownAssistant.Core.Plans;

public readonly record struct PlanTransitionResult(bool Ok, string? ErrorCode = null, bool ShouldExecute = false);

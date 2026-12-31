namespace ShutdownAssistant.Contracts;

public enum PlanStatus
{
    PendingConfirm = 0,
    Scheduled = 1,
    Countdown = 2,
    Submitted = 3,
    Cancelled = 4,
    Voided = 5
}

public enum PlanMode
{
    Immediate = 0,
    DelayMinutes = 1,
    Absolute = 2,
    Recurring = 3
}

public enum AccessKind
{
    None = 0,
    Qq = 1,
    Bemfa = 2
}

public enum MemberRole
{
    Owner = 0,
    Operator = 1,
    Readonly = 2
}

public enum FixedAction
{
    ScheduleImmediate = 1,
    ScheduleDelay = 2,
    ScheduleAbsolute = 3,
    Cancel = 4,
    QueryStatus = 5,
    ConfirmPending = 6,
    SetSimulationMode = 7,
    EnableRealShutdown = 8,
    BeginPairing = 9,
    ListMembers = 10,
    EnterMaintenance = 11,
    ScheduleRecurringDaily = 12,
    SetSharedProtection = 13,
    ResetOwnership = 14,
    RevokeMember = 15,
    SetMemberRole = 16,
    SetDeviceName = 17,
    ExitMaintenance = 18,
    QueryAudit = 19,
    SetAccessKind = 20
}

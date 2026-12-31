using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Core.Security;
using ShutdownAssistant.Data.Repositories;
using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Service;

/// <summary>
/// Parses Bemfa MQTT text with the same grammar as QQ; maps on/off for voice assistants.
/// </summary>
public sealed class BemfaCommandProcessor(
    PlanRepository plans,
    PlanQuery planQuery,
    DeviceRepository devices,
    DedupRepository dedup,
    PlanStateMachine stateMachine,
    AuditRepository audit,
    ILogger<BemfaCommandProcessor> log)
{
    public string? Handle(string messageId, string text)
    {
        var now = DateTimeOffset.UtcNow;
        if (!dedup.TryMark("bemfa:" + messageId, now))
            return null;

        if (devices.GetAccessKind(RequestHandler.DefaultDeviceId) == AccessKind.Qq)
            return "当前入口为 QQ，已忽略巴法云指令。";

        var normalized = text.Trim();
        if (normalized.Equals("off", StringComparison.OrdinalIgnoreCase) ||
            normalized.Equals("关机", StringComparison.OrdinalIgnoreCase))
            normalized = "立即关机";
        if (normalized.Equals("on", StringComparison.OrdinalIgnoreCase))
            return Status();

        var parsed = QqMessageParser.Parse(normalized);
        return parsed.Kind switch
        {
            QqParseKind.Status => Status(),
            QqParseKind.Immediate => Schedule(PlanMode.Immediate, DateTimeOffset.Now.AddSeconds(30), DateTimeOffset.Now),
            QqParseKind.Delay => Schedule(PlanMode.DelayMinutes, DateTimeOffset.Now.AddMinutes(parsed.DelayMinutes ?? 0), DateTimeOffset.Now),
            QqParseKind.Absolute => Absolute(parsed, DateTimeOffset.Now),
            QqParseKind.Cancel => Cancel(parsed, DateTimeOffset.Now),
            QqParseKind.Confirm => Confirm(parsed, DateTimeOffset.Now),
            _ => "未识别。可用：立即关机 / N分钟后关机 / 今天 HH:mm 关机 / 状态 / 取消 CODE"
        };
    }

    private string Status()
    {
        var plan = planQuery.GetActive();
        return plan is null
            ? "当前无计划。"
            : $"任务 {plan.TaskCode} 状态 {plan.Status} 执行 {plan.ExecuteAt:yyyy-MM-dd HH:mm:ss}";
    }

    private string Absolute(QqParseResult parsed, DateTimeOffset now)
    {
        if (parsed.Time is null) return "时间无效。";
        var local = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local);
        var executeAt = new DateTimeOffset(local.Year, local.Month, local.Day,
            parsed.Time.Value.Hour, parsed.Time.Value.Minute, 0, TimeZoneInfo.Local.GetUtcOffset(now));
        if (executeAt <= now) executeAt = executeAt.AddDays(1);
        return Schedule(PlanMode.Absolute, executeAt, now);
    }

    private string Schedule(PlanMode mode, DateTimeOffset executeAt, DateTimeOffset now)
    {
        devices.EnsureDevice(RequestHandler.DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetAccessKind(RequestHandler.DefaultDeviceId, AccessKind.Bemfa);
        var simulation = devices.IsSimulation(RequestHandler.DefaultDeviceId);
        var code = TaskCodeGenerator.Next();
        var plan = Plan.CreatePending(code, mode, executeAt, simulation, now);
        // MQTT 快捷指令无 TOTP 通道：解析成功后自动确认。
        stateMachine.Confirm(plan, now);
        if (!plans.TryInsertActive(plan, "bemfa", "bemfa", out var error))
            return $"无法预约：{error}";
        audit.Write("bemfa_schedule", $"{code}@{executeAt:o}");
        log.LogInformation("Bemfa scheduled {Code}", code);
        return $"已安排 {code}，执行 {executeAt:yyyy-MM-dd HH:mm}。取消请发：取消 {code}";
    }

    private string Cancel(QqParseResult parsed, DateTimeOffset now)
    {
        var plan = planQuery.GetActive();
        if (plan is null || !string.Equals(plan.TaskCode, parsed.TaskCode, StringComparison.OrdinalIgnoreCase))
            return "没有匹配任务。";
        var result = stateMachine.Cancel(plan, now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        audit.Write("bemfa_cancel", plan.TaskCode);
        return result.Ok ? $"已取消 {plan.TaskCode}" : $"无法取消：{result.ErrorCode}";
    }

    private string Confirm(QqParseResult parsed, DateTimeOffset now)
    {
        var plan = planQuery.GetActive();
        if (plan is null || !string.Equals(plan.TaskCode, parsed.TaskCode, StringComparison.OrdinalIgnoreCase))
            return "没有待确认任务。";
        var result = stateMachine.Confirm(plan, now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        return result.Ok ? $"已确认 {plan.TaskCode}" : $"确认失败：{result.ErrorCode}";
    }
}

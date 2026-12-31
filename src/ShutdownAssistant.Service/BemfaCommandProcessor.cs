using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Core.Security;
using ShutdownAssistant.Data.Repositories;
using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Service;

/// <summary>
/// Parses Bemfa MQTT text with the same numeric menu as QQ.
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
            normalized = "1";
        if (normalized.Equals("on", StringComparison.OrdinalIgnoreCase))
            normalized = "4";

        var parsed = QqMessageParser.Parse(normalized);
        var localNow = DateTimeOffset.Now;
        return parsed.Kind switch
        {
            QqParseKind.Menu => QqCommandMenu.Text,
            QqParseKind.Immediate => Schedule(PlanMode.Immediate, localNow.AddSeconds(30), localNow),
            QqParseKind.Delay3 => Schedule(PlanMode.DelayMinutes, localNow.AddMinutes(3), localNow),
            QqParseKind.DelayCustom when parsed.DelayMinutes is { } m =>
                Schedule(PlanMode.DelayMinutes, localNow.AddMinutes(m), localNow),
            QqParseKind.DelayCustom => "请发送：3 <分钟>，例如 3 30",
            QqParseKind.Status => Status(),
            QqParseKind.Cancel => Cancel(localNow),
            QqParseKind.Absolute => Absolute(parsed, localNow),
            QqParseKind.Pair or QqParseKind.PairPrompt or QqParseKind.BindPrompt or QqParseKind.BindLongTerm
                => "巴法云入口无需配对/绑定。发 0 查看菜单。",
            _ => string.IsNullOrWhiteSpace(parsed.Hint)
                ? $"未识别。\n{QqCommandMenu.Text}"
                : $"{parsed.Hint}\n\n{QqCommandMenu.Text}"
        };
    }

    private string Status()
    {
        var plan = planQuery.GetActive();
        return plan is null
            ? "开关机状态：空闲（无关机计划）。"
            : $"开关机状态：有计划 {plan.TaskCode}，{plan.Status}，执行 {plan.ExecuteAt:yyyy-MM-dd HH:mm:ss}。";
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
        stateMachine.Confirm(plan, now);
        if (!plans.TryInsertActive(plan, "bemfa", "bemfa", out var error))
            return $"无法预约：{error}";
        audit.Write("bemfa_schedule", $"{code}@{executeAt:o}");
        log.LogInformation("Bemfa scheduled {Code}", code);
        return $"已安排 {code}，执行 {executeAt:yyyy-MM-dd HH:mm}。发 5 可取消。";
    }

    private string Cancel(DateTimeOffset now)
    {
        var plan = planQuery.GetActive();
        if (plan is null)
            return "当前没有可取消的关机计划。";
        var result = stateMachine.Cancel(plan, now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        audit.Write("bemfa_cancel", plan.TaskCode);
        return result.Ok ? $"已取消关机（{plan.TaskCode}）。" : $"无法取消：{result.ErrorCode}";
    }
}

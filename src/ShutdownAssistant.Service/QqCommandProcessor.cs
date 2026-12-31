using System.Security.Cryptography;
using System.Text;
using ShutdownAssistant.Contracts;
using ShutdownAssistant.Core.Plans;
using ShutdownAssistant.Core.Security;
using ShutdownAssistant.Data.Repositories;
using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Service;

public sealed class QqCommandProcessor(
    PlanRepository plans,
    PlanQuery planQuery,
    DeviceRepository devices,
    MemberRepository members,
    DedupRepository dedup,
    PlanStateMachine stateMachine,
    TotpVerifier totp,
    PairingSession pairing,
    ILogger<QqCommandProcessor> log)
{
    public string? Handle(QqInboundMessage message)
    {
        var now = DateTimeOffset.UtcNow;
        if (Math.Abs((now - message.Timestamp).TotalSeconds) > 60)
            return null;

        if (!dedup.TryMark(message.MessageId, now))
            return null;

        var parsed = QqMessageParser.Parse(message.Content);
        return parsed.Kind switch
        {
            QqParseKind.Pair => HandlePair(message, parsed, now),
            QqParseKind.Status => HandleStatus(message),
            QqParseKind.Immediate => HandleSchedule(message, PlanMode.Immediate, now.AddSeconds(30), now),
            QqParseKind.Delay => HandleSchedule(message, PlanMode.DelayMinutes, now.AddMinutes(parsed.DelayMinutes ?? 0), now),
            QqParseKind.Absolute => HandleAbsolute(message, parsed, now),
            QqParseKind.Confirm => HandleConfirm(message, parsed, now),
            QqParseKind.Cancel => HandleCancel(message, parsed, now),
            _ => "未识别指令。可用：立即关机 / N分钟后关机 / 今天 HH:mm 关机 / 状态 / 确认 CODE TOTP / 取消 CODE / 配对 8位码"
        };
    }

    private string HandlePair(QqInboundMessage message, QqParseResult parsed, DateTimeOffset now)
    {
        if (parsed.PairCode is null || !pairing.TryConsume(parsed.PairCode, now))
            return "配对码无效或已过期。请在电脑上重新生成。";

        var secret = TotpVerifier.GenerateSecret();
        var protectedSecret = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), null, DataProtectionScope.LocalMachine);
        members.Upsert(message.AuthorOpenId, MemberRole.Operator, protectedSecret, null);
        devices.EnsureDevice(RequestHandler.DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetAccessKind(RequestHandler.DefaultDeviceId, AccessKind.Qq);
        log.LogInformation("Paired QQ user {OpenId}", message.AuthorOpenId);
        return $"配对成功。请将此 TOTP 密钥加入验证器：{secret}（仅显示一次）";
    }

    private string HandleStatus(QqInboundMessage message)
    {
        if (!Authorize(message.AuthorOpenId, write: false, out var deny))
            return deny!;
        var plan = planQuery.GetActive();
        if (plan is null)
            return "当前无计划。";
        return $"任务 {plan.TaskCode} 状态 {plan.Status} 执行 {plan.ExecuteAt:yyyy-MM-dd HH:mm:ss} {(plan.Simulation ? "模拟" : "真实")}";
    }

    private string HandleAbsolute(QqInboundMessage message, QqParseResult parsed, DateTimeOffset now)
    {
        if (parsed.Time is null)
            return "时间格式无效。";
        var localNow = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local);
        var executeAt = new DateTimeOffset(
            localNow.Year, localNow.Month, localNow.Day,
            parsed.Time.Value.Hour, parsed.Time.Value.Minute, 0,
            TimeZoneInfo.Local.GetUtcOffset(now));
        if (executeAt <= now)
            executeAt = executeAt.AddDays(1);
        return HandleSchedule(message, PlanMode.Absolute, executeAt, now);
    }

    private string HandleSchedule(QqInboundMessage message, PlanMode mode, DateTimeOffset executeAt, DateTimeOffset now)
    {
        if (!Authorize(message.AuthorOpenId, write: true, out var deny))
            return deny!;
        if (mode != PlanMode.Immediate && executeAt - now < TimeSpan.FromMinutes(1))
            return "目标时间须至少 1 分钟以后。";

        devices.EnsureDevice(RequestHandler.DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        var simulation = devices.IsSimulation(RequestHandler.DefaultDeviceId);
        var code = TaskCodeGenerator.Next();
        var plan = Plan.CreatePending(code, mode, executeAt, simulation, now);
        if (!plans.TryInsertActive(plan, "qq", message.AuthorOpenId, out var error))
            return $"无法预约：{error}";

        return $"将在 {executeAt:yyyy-MM-dd HH:mm} 关机。请在 60 秒内回复「确认 {code}」并附动态码。";
    }

    private string HandleConfirm(QqInboundMessage message, QqParseResult parsed, DateTimeOffset now)
    {
        if (!Authorize(message.AuthorOpenId, write: true, out var deny))
            return deny!;
        var plan = planQuery.GetActive();
        if (plan is null || !string.Equals(plan.TaskCode, parsed.TaskCode, StringComparison.OrdinalIgnoreCase))
            return "没有匹配的待确认任务。";

        var secret = GetTotpSecret(message.AuthorOpenId);
        if (secret is null || parsed.TotpCode is null ||
            !totp.VerifyAndConsume(secret, parsed.TotpCode, message.AuthorOpenId, now))
            return "动态码错误或已锁定。";

        var result = stateMachine.Confirm(plan, now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        return result.Ok
            ? $"已安排 {plan.TaskCode}。到点前可发「取消 {plan.TaskCode}」。"
            : $"确认失败：{result.ErrorCode}";
    }

    private string HandleCancel(QqInboundMessage message, QqParseResult parsed, DateTimeOffset now)
    {
        if (!Authorize(message.AuthorOpenId, write: true, out var deny))
            return deny!;
        var plan = planQuery.GetActive();
        if (plan is null || !string.Equals(plan.TaskCode, parsed.TaskCode, StringComparison.OrdinalIgnoreCase))
            return "没有匹配的可取消任务。";
        var result = stateMachine.Cancel(plan, now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        return result.Ok ? $"已取消 {plan.TaskCode}。" : $"无法取消：{result.ErrorCode}";
    }

    private bool Authorize(string openId, bool write, out string? deny)
    {
        var role = members.GetRole(openId);
        if (role is null)
        {
            deny = "未授权。请先在电脑上添加成员并完成配对。";
            return false;
        }

        if (write && role == MemberRole.Readonly)
        {
            deny = "只读成员不能预约或取消。";
            return false;
        }

        deny = null;
        return true;
    }

    private string? GetTotpSecret(string openId)
    {
        var protectedBytes = members.GetTotpSecretProtected(openId);
        if (protectedBytes is null)
            return null;
        return Encoding.UTF8.GetString(ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.LocalMachine));
    }
}

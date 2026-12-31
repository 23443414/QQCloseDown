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
    PendingInputSession pending,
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

        // Follow-up after 3 / 6 / 7 alone；若用户改发其他菜单项则取消待输入。
        if (pending.Peek(message.AuthorOpenId, now, out var pendingKind))
        {
            if (IsMenuCommand(parsed.Kind))
            {
                pending.Clear(message.AuthorOpenId);
            }
            else
            {
                var followUp = TryHandlePending(message, pendingKind, now);
                if (followUp is not null)
                    return followUp;
            }
        }
        return parsed.Kind switch
        {
            QqParseKind.Menu => QqCommandMenu.Text,
            QqParseKind.Immediate => HandleSchedule(message, PlanMode.Immediate, now.AddSeconds(30), now),
            QqParseKind.Delay3 => HandleSchedule(message, PlanMode.DelayMinutes, now.AddMinutes(3), now),
            QqParseKind.DelayCustom when parsed.DelayMinutes is { } m =>
                HandleSchedule(message, PlanMode.DelayMinutes, now.AddMinutes(m), now),
            QqParseKind.DelayCustom => BeginPending(message.AuthorOpenId, PendingInputKind.DelayMinutes,
                "请发送分钟数（1–1440），例如：30"),
            QqParseKind.Status => HandleStatus(message),
            QqParseKind.Cancel => HandleCancel(message, now),
            QqParseKind.PairPrompt => BeginPending(message.AuthorOpenId, PendingInputKind.PairCode,
                "请发送电脑上显示的 8 位配对码（也可下次直接发这 8 位数字）。"),
            QqParseKind.Pair => HandlePair(message, parsed.PairCode, now),
            QqParseKind.BindPrompt => BeginPending(message.AuthorOpenId, PendingInputKind.BindTotp,
                "请发送验证器中的 6 位长期动态码以完成绑定。"),
            QqParseKind.BindLongTerm => HandleBind(message, parsed.TotpCode, now),
            QqParseKind.Absolute => HandleAbsolute(message, parsed, now),
            _ => string.IsNullOrWhiteSpace(parsed.Hint)
                ? $"未识别「{message.Content.Trim()}」。\n{QqCommandMenu.Text}"
                : $"{parsed.Hint}\n\n{QqCommandMenu.Text}"
        };
    }

    private string? TryHandlePending(QqInboundMessage message, PendingInputKind kind, DateTimeOffset now)
    {
        var raw = QqMessageParser.Normalize(message.Content);

        // Allow cancelling pending with menu / 0
        if (raw is "0" or "显示菜单" or "5" or "取消关机")
        {
            pending.Clear(message.AuthorOpenId);
            return null; // fall through to normal parse
        }

        switch (kind)
        {
            case PendingInputKind.DelayMinutes:
                if (int.TryParse(raw, out var mins) && mins is >= 1 and <= 1440)
                {
                    pending.TryTake(message.AuthorOpenId, now, out _);
                    return HandleSchedule(message, PlanMode.DelayMinutes, now.AddMinutes(mins), now);
                }
                return "请发送 1–1440 的分钟数，例如：30。发 0 可取消并显示菜单。";

            case PendingInputKind.PairCode:
                if (raw.Length == 8 && raw.All(char.IsDigit))
                {
                    pending.TryTake(message.AuthorOpenId, now, out _);
                    return HandlePair(message, raw, now);
                }
                return "请发送 8 位数字配对码。发 0 可取消并显示菜单。";

            case PendingInputKind.BindTotp:
                if (raw.Length == 6 && raw.All(char.IsDigit))
                {
                    pending.TryTake(message.AuthorOpenId, now, out _);
                    return HandleBind(message, raw, now);
                }
                return "请发送 6 位长期动态码。发 0 可取消并显示菜单。";

            default:
                return null;
        }
    }

    private string BeginPending(string openId, PendingInputKind kind, string prompt)
    {
        pending.Set(openId, kind, TimeSpan.FromMinutes(2));
        return prompt;
    }

    private static bool IsMenuCommand(QqParseKind kind) =>
        kind is QqParseKind.Menu or QqParseKind.Immediate or QqParseKind.Delay3
            or QqParseKind.DelayCustom or QqParseKind.Status or QqParseKind.Cancel
            or QqParseKind.PairPrompt or QqParseKind.Pair or QqParseKind.BindPrompt
            or QqParseKind.BindLongTerm;

    private string HandlePair(QqInboundMessage message, string? pairCode, DateTimeOffset now)
    {
        if (pairCode is null || !pairing.TryConsume(pairCode, now))
            return "配对码无效或已过期。请在电脑上重新生成，然后直接发送 8 位数字，或发 6 后再输入。";

        var secret = TotpVerifier.GenerateSecret();
        var protectedSecret = ProtectedData.Protect(Encoding.UTF8.GetBytes(secret), null, DataProtectionScope.LocalMachine);
        members.Upsert(message.AuthorOpenId, MemberRole.Operator, protectedSecret, null);
        devices.EnsureDevice(RequestHandler.DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        devices.SetAccessKind(RequestHandler.DefaultDeviceId, AccessKind.Qq);
        log.LogInformation("Paired QQ user {OpenId}", message.AuthorOpenId);
        return $"配对成功。请将此密钥加入验证器（仅显示一次）：{secret}\n然后发 7，再用验证器 6 位码完成「绑定长期码」。";
    }

    private string HandleBind(QqInboundMessage message, string? totpCode, DateTimeOffset now)
    {
        if (!Authorize(message.AuthorOpenId, write: false, out var deny))
            return deny!;

        var secret = GetTotpSecret(message.AuthorOpenId);
        if (secret is null)
            return "尚未配对。请先在电脑生成配对码，再直接发送 8 位数字完成配对。";

        if (totpCode is null || !totp.VerifyAndConsume(secret, totpCode, message.AuthorOpenId + ":bind", now))
            return "长期动态码错误或已锁定。请重发 7 后再试。";

        // Promote to Owner after successful long-term bind.
        members.Upsert(message.AuthorOpenId, MemberRole.Owner, members.GetTotpSecretProtected(message.AuthorOpenId), null);
        log.LogInformation("Bound long-term TOTP for {OpenId}", message.AuthorOpenId);
        return "长期码绑定成功。之后可用 1/2/3 预约关机，5 直接取消。";
    }

    private string HandleStatus(QqInboundMessage message)
    {
        if (!Authorize(message.AuthorOpenId, write: false, out var deny))
            return deny!;

        devices.EnsureDevice(RequestHandler.DefaultDeviceId, "本机", TimeZoneInfo.Local.Id);
        var sim = devices.IsSimulation(RequestHandler.DefaultDeviceId);
        var plan = planQuery.GetActive();
        if (plan is null)
            return $"开关机状态：空闲（无关机计划），模式={(sim ? "模拟" : "真实")}。";

        return $"开关机状态：有计划 {plan.TaskCode}，{plan.Status}，执行 {plan.ExecuteAt:yyyy-MM-dd HH:mm:ss}，{(plan.Simulation ? "模拟" : "真实")}。";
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
        // Remote numeric menu：直接确认，无需再回动态码。
        stateMachine.Confirm(plan, now);
        if (!plans.TryInsertActive(plan, "qq", message.AuthorOpenId, out var error))
            return $"无法预约：{error}";

        return $"已安排 {code}，将在 {executeAt:yyyy-MM-dd HH:mm} 关机。发 5 或「取消关机」可直接取消。";
    }

    private string HandleCancel(QqInboundMessage message, DateTimeOffset now)
    {
        if (!Authorize(message.AuthorOpenId, write: true, out var deny))
            return deny!;
        var plan = planQuery.GetActive();
        if (plan is null)
            return "当前没有可取消的关机计划。";

        var result = stateMachine.Cancel(plan, now);
        plans.UpdateStatus(plan.TaskCode, plan.Status);
        return result.Ok ? $"已取消关机（{plan.TaskCode}）。" : $"无法取消：{result.ErrorCode}";
    }

    private bool Authorize(string openId, bool write, out string? deny)
    {
        var role = members.GetRole(openId);
        if (role is null)
        {
            deny = "未授权。请先完成配对：电脑生成码后直接发 8 位数字，或发 6。";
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

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ShutdownAssistant.QQ;

public enum QqParseKind
{
    Unknown = 0,
    Menu,
    Immediate,
    Delay3,
    DelayCustom,
    Status,
    Cancel,
    PairPrompt,
    Pair,
    BindPrompt,
    BindLongTerm,
    /// <summary>Legacy absolute time text (optional).</summary>
    Absolute
}

public sealed record QqParseResult(
    QqParseKind Kind,
    int? DelayMinutes = null,
    TimeOnly? Time = null,
    string? TaskCode = null,
    string? TotpCode = null,
    string? PairCode = null,
    string? Hint = null);

public static partial class QqMessageParser
{
    public static QqParseResult Parse(string text)
    {
        var t = Normalize(text);
        if (t.Length == 0)
            return new(QqParseKind.Unknown, Hint: QqCommandMenu.Text);

        // Aliases and numbered menu (exact labels).
        if (t is "0" or "显示菜单")
            return new(QqParseKind.Menu);
        if (t is "1" or "立即关机")
            return new(QqParseKind.Immediate);
        if (t is "2" or "3分钟后关机")
            return new(QqParseKind.Delay3);
        if (t is "3" or "XX分钟后关机" or "xx分钟后关机")
            return new(QqParseKind.DelayCustom); // prompt for minutes
        if (t is "4" or "开关机状态")
            return new(QqParseKind.Status);
        if (t is "5" or "取消关机")
            return new(QqParseKind.Cancel);
        if (t is "6" or "配对动态码")
            return new(QqParseKind.PairPrompt);
        if (t is "7" or "绑定长期码")
            return new(QqParseKind.BindPrompt);

        // 3 <minutes>
        var delayNum = DelayCustomRegex().Match(t);
        if (delayNum.Success)
        {
            var mins = int.Parse(delayNum.Groups[1].Value, CultureInfo.InvariantCulture);
            if (mins is >= 1 and <= 1440)
                return new(QqParseKind.DelayCustom, DelayMinutes: mins);
            return new(QqParseKind.Unknown, Hint: "分钟须在 1–1440 之间。例：3 30");
        }

        // Legacy Chinese delay: N分钟后关机
        var delay = DelayRegex().Match(t);
        if (delay.Success)
        {
            var mins = int.Parse(delay.Groups[1].Value, CultureInfo.InvariantCulture);
            if (mins == 3)
                return new(QqParseKind.Delay3);
            return new(QqParseKind.DelayCustom, DelayMinutes: mins);
        }

        var absolute = AbsoluteRegex().Match(t);
        if (absolute.Success)
            return new(QqParseKind.Absolute, Time: TimeOnly.Parse($"{absolute.Groups[1].Value}:{absolute.Groups[2].Value}", CultureInfo.InvariantCulture));

        // Bare 8-digit pairing code (no need for "6 xxxxxxxx")
        if (BarePairRegex().IsMatch(t))
            return new(QqParseKind.Pair, PairCode: t);

        // 7 <totp> explicit（单独 6 位码由「先发 7」的待输入会话处理）
        var bind = BindRegex().Match(t);
        if (bind.Success)
            return new(QqParseKind.BindLongTerm, TotpCode: bind.Groups[1].Value);

        return new(QqParseKind.Unknown, Hint: QqCommandMenu.Text);
    }

    public static string Normalize(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        var sb = new StringBuilder(text.Length);
        foreach (var ch in text.Trim())
        {
            if (ch is >= '０' and <= '９')
            {
                sb.Append((char)('0' + (ch - '０')));
                continue;
            }

            if (ch is '\u3000' or '\u00A0')
            {
                sb.Append(' ');
                continue;
            }

            sb.Append(ch);
        }

        var t = sb.ToString().Trim();
        t = MentionRegex().Replace(t, " ");
        t = t.Trim().TrimStart('/');
        t = t.Replace('：', ' ');
        t = WhitespaceRegex().Replace(t, " ").Trim();
        return t;
    }

    [GeneratedRegex(@"^3\s+(\d{1,4})$")]
    private static partial Regex DelayCustomRegex();

    [GeneratedRegex(@"^(\d+)\s*分钟后关机$")]
    private static partial Regex DelayRegex();

    [GeneratedRegex(@"^今天\s*(\d{1,2}):(\d{2})\s*关机$")]
    private static partial Regex AbsoluteRegex();

    [GeneratedRegex(@"^7\s+(\d{6})$")]
    private static partial Regex BindRegex();

    [GeneratedRegex(@"^\d{8}$")]
    private static partial Regex BarePairRegex();

    [GeneratedRegex(@"<@!?[^>]+>|<qqbot-at-user\s[^/]*/>")]
    private static partial Regex MentionRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();
}

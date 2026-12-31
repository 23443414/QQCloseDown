using System.Text.RegularExpressions;

namespace ShutdownAssistant.QQ;

public enum QqParseKind
{
    Unknown = 0,
    Immediate,
    Delay,
    Absolute,
    Status,
    Cancel,
    Confirm,
    Pair
}

public sealed record QqParseResult(
    QqParseKind Kind,
    int? DelayMinutes = null,
    TimeOnly? Time = null,
    string? TaskCode = null,
    string? TotpCode = null,
    string? PairCode = null);

public static partial class QqMessageParser
{
    public static QqParseResult Parse(string text)
    {
        var t = text.Trim();
        if (t is "立即关机")
            return new(QqParseKind.Immediate);
        if (t is "状态")
            return new(QqParseKind.Status);

        var delay = DelayRegex().Match(t);
        if (delay.Success)
            return new(QqParseKind.Delay, DelayMinutes: int.Parse(delay.Groups[1].Value));

        var absolute = AbsoluteRegex().Match(t);
        if (absolute.Success)
            return new(QqParseKind.Absolute, Time: TimeOnly.Parse($"{absolute.Groups[1].Value}:{absolute.Groups[2].Value}"));

        var cancel = CancelRegex().Match(t);
        if (cancel.Success)
            return new(QqParseKind.Cancel, TaskCode: cancel.Groups[1].Value.ToUpperInvariant());

        var confirm = ConfirmRegex().Match(t);
        if (confirm.Success)
            return new(QqParseKind.Confirm, TaskCode: confirm.Groups[1].Value.ToUpperInvariant(), TotpCode: confirm.Groups[2].Value);

        var pair = PairRegex().Match(t);
        if (pair.Success)
            return new(QqParseKind.Pair, PairCode: pair.Groups[1].Value);

        return new(QqParseKind.Unknown);
    }

    [GeneratedRegex(@"^(\d+)\s*分钟后关机$")]
    private static partial Regex DelayRegex();

    [GeneratedRegex(@"^今天\s*(\d{1,2}):(\d{2})\s*关机$")]
    private static partial Regex AbsoluteRegex();

    [GeneratedRegex(@"^取消\s*([A-Za-z0-9]{4})$", RegexOptions.IgnoreCase)]
    private static partial Regex CancelRegex();

    [GeneratedRegex(@"^确认\s*([A-Za-z0-9]{4})\s*(\d{6})$", RegexOptions.IgnoreCase)]
    private static partial Regex ConfirmRegex();

    [GeneratedRegex(@"^配对\s*(\d{8})$")]
    private static partial Regex PairRegex();
}

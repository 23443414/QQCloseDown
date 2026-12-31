using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Core.Tests;

public class QqMessageParserTests
{
    [Theory]
    [InlineData("立即关机", QqParseKind.Immediate)]
    [InlineData("30 分钟后关机", QqParseKind.Delay)]
    [InlineData("今天 23:30 关机", QqParseKind.Absolute)]
    [InlineData("状态", QqParseKind.Status)]
    [InlineData("取消 A72F", QqParseKind.Cancel)]
    [InlineData("确认 A72F 482916", QqParseKind.Confirm)]
    [InlineData("配对 12345678", QqParseKind.Pair)]
    public void Parses(string text, QqParseKind kind)
        => Assert.Equal(kind, QqMessageParser.Parse(text).Kind);
}

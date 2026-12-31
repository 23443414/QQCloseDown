using ShutdownAssistant.QQ;

namespace ShutdownAssistant.Core.Tests;

public class QqMessageParserTests
{
    [Theory]
    [InlineData("0", QqParseKind.Menu)]
    [InlineData("显示菜单", QqParseKind.Menu)]
    [InlineData("1", QqParseKind.Immediate)]
    [InlineData("立即关机", QqParseKind.Immediate)]
    [InlineData("2", QqParseKind.Delay3)]
    [InlineData("3分钟后关机", QqParseKind.Delay3)]
    [InlineData("3", QqParseKind.DelayCustom)]
    [InlineData("XX分钟后关机", QqParseKind.DelayCustom)]
    [InlineData("3 30", QqParseKind.DelayCustom)]
    [InlineData("4", QqParseKind.Status)]
    [InlineData("开关机状态", QqParseKind.Status)]
    [InlineData("5", QqParseKind.Cancel)]
    [InlineData("取消关机", QqParseKind.Cancel)]
    [InlineData("6", QqParseKind.PairPrompt)]
    [InlineData("配对动态码", QqParseKind.PairPrompt)]
    [InlineData("7", QqParseKind.BindPrompt)]
    [InlineData("绑定长期码", QqParseKind.BindPrompt)]
    [InlineData("12345678", QqParseKind.Pair)]
    [InlineData("7 482916", QqParseKind.BindLongTerm)]
    public void Parses(string text, QqParseKind kind)
        => Assert.Equal(kind, QqMessageParser.Parse(text).Kind);

    [Fact]
    public void Custom_delay_minutes()
        => Assert.Equal(30, QqMessageParser.Parse("3 30").DelayMinutes);

    [Fact]
    public void Bare_pair_code()
        => Assert.Equal("12345678", QqMessageParser.Parse("12345678").PairCode);
}

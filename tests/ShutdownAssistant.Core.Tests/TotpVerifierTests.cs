using ShutdownAssistant.Core.Security;

namespace ShutdownAssistant.Core.Tests;

public class TotpVerifierTests
{
    [Fact]
    public void Accepts_current_code_once()
    {
        var secret = TotpVerifier.GenerateSecret();
        var v = new TotpVerifier();
        var code = v.ComputeCode(secret, DateTimeOffset.UtcNow);
        Assert.True(v.VerifyAndConsume(secret, code, "user1", DateTimeOffset.UtcNow));
        Assert.False(v.VerifyAndConsume(secret, code, "user1", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Lockout_after_five_failures()
    {
        var secret = TotpVerifier.GenerateSecret();
        var v = new TotpVerifier();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 5; i++)
            Assert.False(v.VerifyAndConsume(secret, "000000", "user2", now));
        var real = v.ComputeCode(secret, now);
        Assert.False(v.VerifyAndConsume(secret, real, "user2", now));
        Assert.True(v.VerifyAndConsume(secret, v.ComputeCode(secret, now.AddMinutes(11)), "user2", now.AddMinutes(11)));
    }

    [Fact]
    public void Task_codes_are_four_alnum_uppercase()
    {
        var code = TaskCodeGenerator.Next();
        Assert.Equal(4, code.Length);
        Assert.Matches("^[A-Z0-9]{4}$", code);
    }
}

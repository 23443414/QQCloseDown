using System.Security.Cryptography;
using OtpNet;

namespace ShutdownAssistant.Core.Security;

public sealed class TotpVerifier
{
    private readonly Dictionary<string, (int Failures, DateTimeOffset? LockedUntil, string? LastConsumed)> _state = new();

    public static string GenerateSecret() => Base32Encoding.ToString(KeyGeneration.GenerateRandomKey(20));

    public string ComputeCode(string base32Secret, DateTimeOffset utcNow)
    {
        var key = Base32Encoding.ToBytes(base32Secret);
        var totp = new Totp(key, step: 30, totpSize: 6);
        return totp.ComputeTotp(utcNow.UtcDateTime);
    }

    public bool VerifyAndConsume(string base32Secret, string code, string userKey, DateTimeOffset utcNow)
    {
        _state.TryGetValue(userKey, out var s);
        if (s.LockedUntil is { } until && utcNow < until)
            return false;

        var expected = ComputeCode(base32Secret, utcNow);
        if (!FixedTimeEquals(expected, code) || s.LastConsumed == code)
        {
            var failures = s.Failures + 1;
            DateTimeOffset? lockUntil = failures >= 5 ? utcNow.AddMinutes(10) : s.LockedUntil;
            _state[userKey] = (failures >= 5 ? 0 : failures, lockUntil, s.LastConsumed);
            return false;
        }

        _state[userKey] = (0, null, code);
        return true;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }
}

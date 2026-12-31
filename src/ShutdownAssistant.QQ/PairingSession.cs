using System.Security.Cryptography;

namespace ShutdownAssistant.QQ;

public sealed class PairingSession
{
    private readonly object _gate = new();
    private string? _code;
    private DateTimeOffset _expires;

    public string Begin(TimeSpan ttl)
    {
        lock (_gate)
        {
            Span<char> chars = stackalloc char[8];
            for (var i = 0; i < 8; i++)
                chars[i] = (char)('0' + RandomNumberGenerator.GetInt32(0, 10));
            _code = new string(chars);
            _expires = DateTimeOffset.UtcNow.Add(ttl);
            return _code;
        }
    }

    public bool TryConsume(string code, DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            if (_code is null || utcNow > _expires)
                return false;
            if (!FixedTimeEquals(_code, code))
                return false;
            _code = null;
            return true;
        }
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        if (a.Length != b.Length) return false;
        var diff = 0;
        for (var i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
        return diff == 0;
    }
}

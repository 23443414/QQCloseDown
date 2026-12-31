namespace ShutdownAssistant.QQ;

public enum PendingInputKind
{
    None = 0,
    DelayMinutes = 1,
    PairCode = 2,
    BindTotp = 3
}

/// <summary>
/// Per-user follow-up input after choosing 3 / 6 / 7 alone.
/// </summary>
public sealed class PendingInputSession
{
    private readonly object _gate = new();
    private readonly Dictionary<string, (PendingInputKind Kind, DateTimeOffset Expires)> _map = new();

    public void Set(string userKey, PendingInputKind kind, TimeSpan ttl)
    {
        lock (_gate)
            _map[userKey] = (kind, DateTimeOffset.UtcNow.Add(ttl));
    }

    public void Clear(string userKey)
    {
        lock (_gate)
            _map.Remove(userKey);
    }

    public bool TryTake(string userKey, DateTimeOffset utcNow, out PendingInputKind kind)
    {
        lock (_gate)
        {
            if (!_map.TryGetValue(userKey, out var entry) || utcNow > entry.Expires)
            {
                _map.Remove(userKey);
                kind = PendingInputKind.None;
                return false;
            }

            kind = entry.Kind;
            _map.Remove(userKey);
            return true;
        }
    }

    public bool Peek(string userKey, DateTimeOffset utcNow, out PendingInputKind kind)
    {
        lock (_gate)
        {
            if (!_map.TryGetValue(userKey, out var entry) || utcNow > entry.Expires)
            {
                _map.Remove(userKey);
                kind = PendingInputKind.None;
                return false;
            }

            kind = entry.Kind;
            return true;
        }
    }
}

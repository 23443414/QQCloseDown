namespace ShutdownAssistant.Service;

public sealed class SharedConsentGate
{
    private readonly object _gate = new();
    private DateTimeOffset? _grantedUntil;

    public void Grant(TimeSpan ttl)
    {
        lock (_gate)
            _grantedUntil = DateTimeOffset.Now.Add(ttl);
    }

    public bool IsGranted(DateTimeOffset now)
    {
        lock (_gate)
            return _grantedUntil is { } until && now <= until;
    }
}

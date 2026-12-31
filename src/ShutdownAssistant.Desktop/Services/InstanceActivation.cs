using System.Threading;

namespace ShutdownAssistant.Desktop.Services;

/// <summary>
/// Single-instance helper: a second process signals the first to show UI, then exits.
/// </summary>
public sealed class InstanceActivation : IDisposable
{
    public const string MutexName = @"Local\ShutdownAssistant.Desktop.Singleton";
    public const string EventName = @"Local\ShutdownAssistant.Desktop.Show";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _showEvent;
    private readonly CancellationTokenSource _cts = new();
    private Thread? _listener;

    public bool IsPrimary { get; }

    public InstanceActivation()
    {
        _mutex = new Mutex(true, MutexName, out var created);
        IsPrimary = created;
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
        if (!IsPrimary)
            _mutex.Dispose();
    }

    public static void SignalShow()
    {
        using var ev = EventWaitHandle.OpenExisting(EventName);
        ev.Set();
    }

    public void StartListening(Action onShow)
    {
        if (!IsPrimary) return;
        _listener = new Thread(() =>
        {
            try
            {
                while (!_cts.IsCancellationRequested)
                {
                    if (_showEvent.WaitOne(500))
                    {
                        var dispatcher = System.Windows.Application.Current?.Dispatcher;
                        dispatcher?.BeginInvoke(onShow);
                    }
                }
            }
            catch (ObjectDisposedException)
            {
                // shutting down
            }
        })
        {
            IsBackground = true,
            Name = "DesktopShowListener"
        };
        _listener.Start();
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _showEvent.Set(); } catch { /* ignore */ }
        _showEvent.Dispose();
        if (IsPrimary)
        {
            try { _mutex.ReleaseMutex(); } catch { /* ignore */ }
            _mutex.Dispose();
        }
        _cts.Dispose();
    }
}

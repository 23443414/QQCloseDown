using ShutdownAssistant.Contracts;
using ShutdownAssistant.Ipc;

namespace ShutdownAssistant.Desktop.Services;

public sealed class DesktopIpc
{
    public Task<IpcResponse> SendAsync(IpcRequest request, CancellationToken ct = default)
        => new IpcClient().SendAsync(request, ct);
}

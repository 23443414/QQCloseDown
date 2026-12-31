using System.IO.Pipes;
using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Ipc;

public sealed class IpcClient
{
    public async Task<IpcResponse> SendAsync(IpcRequest request, CancellationToken ct = default)
    {
        await using var pipe = new NamedPipeClientStream(
            ".",
            PipeNames.Default,
            PipeDirection.InOut,
            PipeOptions.Asynchronous);

        await pipe.ConnectAsync(3000, ct);
        await IpcServer.WriteFrameAsync(pipe, JsonIpcSerializer.SerializeRequest(request), ct);
        var responseBytes = await IpcServer.ReadFrameAsync(pipe, ct);
        return JsonIpcSerializer.DeserializeResponse(responseBytes);
    }
}

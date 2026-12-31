using System.IO.Pipes;
using System.Buffers.Binary;

namespace ShutdownAssistant.Ipc;

public sealed class IpcServer
{
    private readonly Func<Contracts.IpcRequest, CancellationToken, Task<Contracts.IpcResponse>> _handler;

    public IpcServer(Func<Contracts.IpcRequest, CancellationToken, Task<Contracts.IpcResponse>> handler)
        => _handler = handler;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await using var pipe = new NamedPipeServerStream(
                PipeNames.Default,
                PipeDirection.InOut,
                1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous);

            await pipe.WaitForConnectionAsync(cancellationToken);
            try
            {
                var requestBytes = await ReadFrameAsync(pipe, cancellationToken);
                var request = JsonIpcSerializer.DeserializeRequest(requestBytes);
                var response = await _handler(request, cancellationToken);
                await WriteFrameAsync(pipe, JsonIpcSerializer.SerializeResponse(response), cancellationToken);
            }
            catch (Exception)
            {
                // Keep listening for next client.
            }
        }
    }

    internal static async Task<byte[]> ReadFrameAsync(Stream stream, CancellationToken ct)
    {
        var lenBuf = new byte[4];
        await stream.ReadExactlyAsync(lenBuf, ct);
        var len = BinaryPrimitives.ReadInt32LittleEndian(lenBuf);
        if (len is < 0 or > 1_000_000)
            throw new InvalidDataException("Invalid frame length.");
        var payload = new byte[len];
        await stream.ReadExactlyAsync(payload, ct);
        return payload;
    }

    internal static async Task WriteFrameAsync(Stream stream, byte[] payload, CancellationToken ct)
    {
        var lenBuf = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(lenBuf, payload.Length);
        await stream.WriteAsync(lenBuf, ct);
        await stream.WriteAsync(payload, ct);
        await stream.FlushAsync(ct);
    }
}

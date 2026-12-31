using System.Text.Json;
using ShutdownAssistant.Contracts;

namespace ShutdownAssistant.Ipc;

public static class JsonIpcSerializer
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static byte[] SerializeResponse(IpcResponse r) => JsonSerializer.SerializeToUtf8Bytes(r, Options);

    public static byte[] SerializeRequest(IpcRequest r) => JsonSerializer.SerializeToUtf8Bytes(r, Options);

    public static IpcRequest DeserializeRequest(ReadOnlySpan<byte> utf8) =>
        JsonSerializer.Deserialize<IpcRequest>(utf8, Options)!;

    public static IpcResponse DeserializeResponse(ReadOnlySpan<byte> utf8) =>
        JsonSerializer.Deserialize<IpcResponse>(utf8, Options)!;
}

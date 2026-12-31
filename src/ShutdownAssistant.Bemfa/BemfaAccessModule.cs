using System.Security.Authentication;
using System.Text;
using Microsoft.Extensions.Logging;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;

namespace ShutdownAssistant.Bemfa;

public sealed class BemfaAccessModule(ILogger<BemfaAccessModule> log) : IAsyncDisposable
{
    public const string BrokerHost = "bemfa.com";
    public const int TlsPort = 9503;

    private Func<string, string, CancellationToken, Task<string?>>? _handler;
    private IMqttClient? _client;
    private DateTimeOffset _subscribedAt = DateTimeOffset.MinValue;

    public void SetHandler(Func<string, string, CancellationToken, Task<string?>> handler)
        => _handler = handler;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var options = BemfaConfigStore.Load();
        if (!options.IsConfigured)
        {
            log.LogInformation("Bemfa not configured; module idle.");
            return Task.CompletedTask;
        }

        if (_handler is null)
        {
            log.LogWarning("Bemfa configured but handler missing.");
            return Task.CompletedTask;
        }

        _ = Task.Run(() => RunLoopAsync(options, cancellationToken), cancellationToken);
        return Task.CompletedTask;
    }

    private async Task RunLoopAsync(BemfaOptions options, CancellationToken ct)
    {
        var factory = new MqttFactory();
        var delay = TimeSpan.FromSeconds(5);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                await ConnectOnceAsync(factory, options, ct);
                delay = TimeSpan.FromSeconds(5);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Bemfa MQTT disconnected; retry in {Delay}s", delay.TotalSeconds);
            }

            try
            {
                await Task.Delay(delay, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 120));
        }
    }

    private async Task ConnectOnceAsync(MqttFactory factory, BemfaOptions options, CancellationToken ct)
    {
        await DisposeClientAsync();

        var clientId = string.IsNullOrWhiteSpace(options.ClientId) ? options.Uid! : options.ClientId!;
        // Bemfa private-key auth: client id = uid; username/password unused.
        if (!string.IsNullOrWhiteSpace(options.Uid))
            clientId = options.Uid!;

        _client = factory.CreateMqttClient();
        _client.ApplicationMessageReceivedAsync += e => OnMessageAsync(e, options, ct);

        var mqttOptions = new MqttClientOptionsBuilder()
            .WithClientId(clientId)
            .WithTcpServer(BrokerHost, TlsPort)
            .WithTlsOptions(new MqttClientTlsOptions
            {
                UseTls = true,
                SslProtocol = SslProtocols.Tls12
            })
            .WithKeepAlivePeriod(TimeSpan.FromSeconds(60))
            .WithCleanSession()
            .Build();

        log.LogInformation("Connecting Bemfa MQTT {Host}:{Port} topics {Cmd}/{Ack}", BrokerHost, TlsPort, options.CmdTopic, options.AckTopic);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct);
        linked.CancelAfter(TimeSpan.FromSeconds(20));
        await _client.ConnectAsync(mqttOptions, linked.Token);

        await _client.SubscribeAsync(new MqttTopicFilterBuilder()
            .WithTopic(options.CmdTopic)
            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
            .Build(), ct);

        _subscribedAt = DateTimeOffset.UtcNow;
        log.LogInformation("Bemfa MQTT connected and subscribed to {Topic}", options.CmdTopic);

        while (!ct.IsCancellationRequested && _client.IsConnected)
            await Task.Delay(TimeSpan.FromSeconds(2), ct);

        throw new InvalidOperationException("Bemfa MQTT session ended");
    }

    private async Task OnMessageAsync(MqttApplicationMessageReceivedEventArgs e, BemfaOptions options, CancellationToken ct)
    {
        // Skip retained/replay burst right after subscribe.
        if (DateTimeOffset.UtcNow - _subscribedAt < TimeSpan.FromSeconds(3))
        {
            log.LogDebug("Ignoring Bemfa replay window message on {Topic}", e.ApplicationMessage.Topic);
            return;
        }

        var payload = e.ApplicationMessage.ConvertPayloadToString() ?? "";
        if (string.IsNullOrWhiteSpace(payload))
            return;

        var messageId = $"{e.ApplicationMessage.Topic}:{payload.GetHashCode():X8}:{DateTimeOffset.UtcNow.Ticks}";
        string? reply = null;
        try
        {
            if (_handler is not null)
                reply = await _handler(messageId, payload.Trim(), ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Bemfa command handler failed");
            reply = "处理失败";
        }

        if (string.IsNullOrWhiteSpace(reply) || _client is null || !_client.IsConnected)
            return;

        try
        {
            var ackTopic = options.AckTopic.EndsWith("/up", StringComparison.OrdinalIgnoreCase)
                ? options.AckTopic
                : options.AckTopic + "/up";
            var msg = new MqttApplicationMessageBuilder()
                .WithTopic(ackTopic)
                .WithPayload(Encoding.UTF8.GetBytes(reply))
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce)
                .Build();
            await _client.PublishAsync(msg, ct);
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Failed to publish Bemfa ack");
        }
    }

    private async Task DisposeClientAsync()
    {
        if (_client is null)
            return;
        try
        {
            if (_client.IsConnected)
                await _client.DisconnectAsync();
        }
        catch
        {
            // ignore
        }

        _client.Dispose();
        _client = null;
    }

    public async ValueTask DisposeAsync() => await DisposeClientAsync();
}

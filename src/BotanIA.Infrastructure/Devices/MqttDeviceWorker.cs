using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;
using BotanIA.Application.Devices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Protocol;

namespace BotanIA.Infrastructure.Devices;

public sealed class MqttDeviceWorker(IServiceScopeFactory scopes, IOptions<MqttOptions> configuration,
    TimeProvider clock, ILogger<MqttDeviceWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = configuration.Value;
        if (!settings.Enabled) { logger.LogInformation("Ingestion MQTT deshabilitada (Mqtt:Enabled=false)."); return; }
        var factory = new MqttClientFactory();
        using var client = factory.CreateMqttClient();
        int reconnectRequested = 0;
        client.DisconnectedAsync += args =>
        {
            if (!stoppingToken.IsCancellationRequested)
                logger.LogWarning("MQTT desconectado. Cliente {ClientId}; motivo {Reason}; error {ErrorType}.",
                    settings.ClientId, args.Reason, args.Exception?.GetType().Name);
            return Task.CompletedTask;
        };
        var options = new MqttClientOptionsBuilder().WithClientId(settings.ClientId)
            .WithTcpServer(settings.Host, settings.Port).WithCredentials(settings.Username, settings.Password)
            .WithTlsOptions(tls => tls.UseTls()).WithCleanSession(false)
            .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V311)
            .WithTimeout(TimeSpan.FromSeconds(10)).Build();
        client.ApplicationMessageReceivedAsync += async args =>
        {
            try
            {
                var message = args.ApplicationMessage;
                if (message.Retain || message.Payload.Length > 8192) return;
                var topic = message.Topic.Split('/');
                if (topic.Length is not (3 or 4) || topic[0] != settings.TopicPrefix ||
                    !Regex.IsMatch(topic[1], "^[A-Za-z0-9_-]{1,64}$")) return;
                var payload = new UTF8Encoding(false, true).GetString(message.Payload.ToArray());
                using var scope = scopes.CreateScope();
                var store = scope.ServiceProvider.GetRequiredService<IDeviceStore>();
                DeviceEvent? change = null;
                var now = clock.GetUtcNow();
                if (topic.Length == 4 && topic[2] == "config" && topic[3] == "state")
                {
                    var report = DeviceProtocol.ParseConfiguration(payload, topic[1]);
                    change = await scope.ServiceProvider.GetRequiredService<DeviceConfigurationStore>()
                        .SaveAsync(topic[1], report, now, stoppingToken);
                    if (change is not null)
                        await client.PublishAsync(new MqttApplicationMessageBuilder()
                            .WithTopic($"{settings.TopicPrefix}/{topic[1]}/config/ack")
                            .WithPayload(System.Text.Json.JsonSerializer.Serialize(new { version = 2,
                                epoch = report.Settings.Epoch, revision = report.Settings.Revision }))
                            .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce).WithRetainFlag(false).Build(), stoppingToken);
                }
                else if (topic.Length == 3 && topic[2] == "telemetry")
                {
                    var telemetry = DeviceProtocol.Parse(payload, topic[1], now);
                    using (telemetry.RawPayload) change = await store.IngestAsync(topic[1], telemetry, now, stoppingToken);
                }
                else if (topic.Length == 3 && topic[2] == "status")
                    change = await store.StatusAsync(topic[1], DeviceProtocol.ParseStatus(payload), now, stoppingToken);
                if (change is not null)
                    await scope.ServiceProvider.GetRequiredService<IDeviceEventPublisher>().PublishAsync(change, stoppingToken);
            }
            catch (Exception ex) when (ex is DeviceException or DecoderFallbackException)
            {
                logger.LogWarning("Mensaje MQTT descartado por contrato invalido.");
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { args.ProcessingFailed = true; }
            catch (Exception ex)
            {
                args.ProcessingFailed = true;
                logger.LogError(ex, "Fallo al persistir MQTT; se reconectara para recuperar mensajes pendientes.");
                Interlocked.Exchange(ref reconnectRequested, 1);
            }
        };
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (Interlocked.Exchange(ref reconnectRequested, 0) == 1 && client.IsConnected)
                    await client.DisconnectAsync();
                if (!client.IsConnected)
                {
                    await client.ConnectAsync(options, stoppingToken);
                    var subscription = factory.CreateSubscribeOptionsBuilder()
                        .WithTopicFilter(f => f.WithTopic(settings.TopicPrefix + "/+/telemetry").WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce))
                        .WithTopicFilter(f => f.WithTopic(settings.TopicPrefix + "/+/config/state").WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce))
                        .WithTopicFilter(f => f.WithTopic(settings.TopicPrefix + "/+/status").WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)).Build();
                    var result = await client.SubscribeAsync(subscription, stoppingToken);
                    if (result.Items.Any(i => (int)i.ResultCode >= 128))
                        throw new InvalidOperationException("El broker rechazo la suscripcion MQTT; revisar ACL.");
                    logger.LogInformation("Suscripcion MQTT de dispositivos activa. Cliente {ClientId}.", settings.ClientId);
                }
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "MQTT no disponible; reintento en 5 segundos.");
                if (client.IsConnected) { try { await client.DisconnectAsync(); } catch { } }
                await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
            }
        }
        if (client.IsConnected) await client.DisconnectAsync();
    }
}

public sealed class DeviceConnectivityWorker(IServiceScopeFactory scopes, IOptions<MqttOptions> configuration,
    TimeProvider clock, ILogger<DeviceConnectivityWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.Value.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
                using var scope = scopes.CreateScope();
                var now = clock.GetUtcNow();
                var changes = await scope.ServiceProvider.GetRequiredService<IDeviceStore>()
                    .MarkOfflineAsync(now.AddSeconds(-configuration.Value.OfflineAfterSeconds), now, stoppingToken);
                foreach (var change in changes)
                    await scope.ServiceProvider.GetRequiredService<IDeviceEventPublisher>().PublishAsync(change, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "No se pudo actualizar la conectividad de dispositivos."); }
        }
    }
}

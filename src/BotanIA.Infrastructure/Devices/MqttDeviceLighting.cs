using System.Buffers;
using System.Text.Json;
using BotanIA.Application.Devices;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Protocol;

namespace BotanIA.Infrastructure.Devices;

// Conexion breve por solicitud: cada comando tiene correlacion, vencimiento y confirmacion propia.
public sealed class MqttDeviceLighting(IOptions<MqttOptions> configuration, TimeProvider clock) : IDeviceLighting
{
    public async Task<LedBrightnessResult> SetAsync(string externalId, int brightness, CancellationToken ct)
    {
        if (brightness is < 15 or > 50)
            throw new DeviceException(DeviceError.Invalid, "El brillo debe estar entre 15 y 50 %.");
        var settings = configuration.Value;
        if (!settings.Enabled) throw new DeviceException(DeviceError.Conflict, "La comunicacion con el equipo esta deshabilitada.");
        var correlation = Guid.NewGuid().ToString();
        var topic = $"{settings.TopicPrefix}/{externalId}";
        var completion = new TaskCompletionSource<LedBrightnessResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        using var client = new MqttClientFactory().CreateMqttClient();
        client.ApplicationMessageReceivedAsync += args =>
        {
            try
            {
                if (args.ApplicationMessage.Retain || args.ApplicationMessage.Topic != topic + "/lighting/ack"
                    || args.ApplicationMessage.Payload.Length > 1024) return Task.CompletedTask;
                using var json = JsonDocument.Parse(args.ApplicationMessage.Payload.ToArray());
                var value = json.RootElement;
                if (value.GetProperty("version").GetInt32() == 1
                    && value.GetProperty("correlationId").GetString() == correlation
                    && value.GetProperty("brightness").GetInt32() == brightness
                    && value.GetProperty("applied").GetBoolean()) completion.TrySetResult(new(brightness));
            }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException) { }
            return Task.CompletedTask;
        };
        try
        {
            var options = new MqttClientOptionsBuilder().WithClientId("botania-light-" + correlation)
                .WithTcpServer(settings.Host, settings.Port).WithCredentials(settings.Username, settings.Password)
                .WithTlsOptions(tls => tls.UseTls()).WithCleanSession()
                .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V311).Build();
            await client.ConnectAsync(options, timeout.Token);
            var subscription = new MqttClientFactory().CreateSubscribeOptionsBuilder()
                .WithTopicFilter(f => f.WithTopic(topic + "/lighting/ack").WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)).Build();
            var subscribed = await client.SubscribeAsync(subscription, timeout.Token);
            if (subscribed.Items.Any(i => (int)i.ResultCode >= 128))
                throw new DeviceException(DeviceError.Conflict, "El servicio no permite recibir la confirmacion del equipo.");
            // Orden estable tambien para el parser acotado del firmware; no se retiene ni se encola offline.
            var payload = JsonSerializer.Serialize(new { version = 1, correlationId = correlation, brightness,
                expiresAt = clock.GetUtcNow().AddSeconds(10).ToUnixTimeSeconds() });
            await client.PublishAsync(new MqttApplicationMessageBuilder().WithTopic(topic + "/lighting/set")
                .WithPayload(payload).WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce).WithRetainFlag(false).Build(), timeout.Token);
            return await completion.Task.WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new DeviceException(DeviceError.Conflict, "El equipo no confirmo el cambio. Revisa su conexion y volve a intentar."); }
        catch (MQTTnet.Exceptions.MqttCommunicationException)
        { throw new DeviceException(DeviceError.Conflict, "No pudimos comunicarnos con el equipo. Volve a intentar."); }
        finally
        {
            if (client.IsConnected)
            {
                using var disconnectTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                try { await client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), disconnectTimeout.Token); }
                catch { /* La conexion se libera tambien mediante Dispose. */ }
            }
        }
    }
}

using System.Buffers;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Devices;
using Microsoft.Extensions.Options;
using MQTTnet;
using MQTTnet.Protocol;

namespace BotanIA.Infrastructure.Devices;

public sealed class MqttDeviceSettings(IOptions<MqttOptions> configuration, TimeProvider clock) : IDeviceSettings, IDeviceNames, IDeviceWatering
{
    public Task<DeviceSettingsResult> SetAsync(string externalId, DeviceState state, DeviceSettingsRequest request, CancellationToken ct)
    {
        var patch = DeviceProtocol.ValidateRequest(state, request, clock.GetUtcNow());
        return SendAsync(externalId, request, patch, ct);
    }

    public Task<DeviceSettingsResult> SetNamesAsync(string externalId, DeviceState state, string[] names, bool[] enabled, CancellationToken ct)
    {
        var request = new DeviceSettingsRequest(state.BootId, state.Settings.Epoch, state.Settings.Revision, new());
        var patch = DeviceProtocol.ValidateNames(state, request, names, clock.GetUtcNow(), enabled);
        return SendAsync(externalId, request, patch, ct);
    }

    public Task<DeviceSettingsResult> ConfigureAsync(DeviceDto device, DeviceWateringRequest request, CancellationToken ct)
    {
        var patch=DeviceWateringProtocol.Configuration(device,request,clock.GetUtcNow());
        return SendAsync(device.ExternalId,new(request.BootId,request.Epoch,request.ExpectedRevision,new()),patch,ct);
    }
    public Task<DeviceSettingsResult> CommandAsync(DeviceDto device,string action,DeviceWateringCommand request,CancellationToken ct)
    {
        DeviceWateringProtocol.Command(device,action,request,clock.GetUtcNow());
        return SendAsync(device.ExternalId,new(request.BootId,request.Epoch,request.ExpectedRevision,new()),default,ct,action,request.DurationMs);
    }
    private async Task<DeviceSettingsResult> SendAsync(string externalId, DeviceSettingsRequest request, JsonElement patch, CancellationToken ct,string kind="config",int? durationMs=null)
    {
        var settings = configuration.Value;
        if (!settings.Enabled) throw new DeviceException(DeviceError.Conflict, "La comunicación con el equipo está deshabilitada.");
        string id = Guid.NewGuid().ToString(), topic = $"{settings.TopicPrefix}/{externalId}";
        var completion = new TaskCompletionSource<DeviceSettingsResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        var factory = new MqttClientFactory();
        using var client = factory.CreateMqttClient();
        client.ApplicationMessageReceivedAsync += args =>
        {
            var message = args.ApplicationMessage;
            if (message.Retain || message.Topic != topic + "/command/ack" || message.Payload.Length > 2048) return Task.CompletedTask;
            try
            {
                var payload=Encoding.UTF8.GetString(message.Payload.ToArray());
                var result = kind=="config"?DeviceProtocol.ReadAcknowledgement(payload,id,request)
                    :DeviceWateringProtocol.ReadAcknowledgement(payload,id,new(request.BootId,request.Epoch,request.ExpectedRevision,durationMs));
                if (result is not null) completion.TrySetResult(result);
            }
            catch (DeviceException ex) { completion.TrySetException(ex); }
            catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or OverflowException) { }
            return Task.CompletedTask;
        };
        try
        {
            var options = new MqttClientOptionsBuilder().WithClientId("botania-settings-" + id)
                .WithTcpServer(settings.Host, settings.Port).WithCredentials(settings.Username, settings.Password)
                .WithTlsOptions(tls => tls.UseTls()).WithCleanSession()
                .WithProtocolVersion(MQTTnet.Formatter.MqttProtocolVersion.V311).Build();
            await client.ConnectAsync(options, timeout.Token);
            var subscription = factory.CreateSubscribeOptionsBuilder().WithTopicFilter(f => f.WithTopic(topic + "/command/ack")
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)).Build();
            var subscribed = await client.SubscribeAsync(subscription, timeout.Token);
            if (subscribed.Items.Any(i => (int)i.ResultCode >= 128))
                throw new DeviceException(DeviceError.Conflict, "El servicio no permite recibir la confirmación del equipo.");
            var payload = kind=="config"?JsonSerializer.Serialize(new { version = 2, kind, id, bootId = request.BootId,
                expiresAt = clock.GetUtcNow().AddSeconds(10).ToUnixTimeSeconds(), epoch = request.Epoch,
                expectedRevision = request.ExpectedRevision, patch })
                :JsonSerializer.Serialize(new {version=2,kind,id,bootId=request.BootId,
                    expiresAt=clock.GetUtcNow().AddSeconds(10).ToUnixTimeSeconds(),epoch=request.Epoch,
                    expectedRevision=request.ExpectedRevision,durationMs});
            await client.PublishAsync(new MqttApplicationMessageBuilder().WithTopic(topic + "/command/set").WithPayload(payload)
                .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtMostOnce).WithRetainFlag(false).Build(), timeout.Token);
            return await completion.Task.WaitAsync(timeout.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        { throw new DeviceException(DeviceError.Conflict, "No llegó la confirmación. El cambio podría haberse aplicado: revisá los valores actuales antes de reintentar."); }
        catch (MQTTnet.Exceptions.MqttCommunicationException)
        { throw new DeviceException(DeviceError.Conflict, "No pudimos comunicarnos con el equipo. Revisá su conexión."); }
        finally
        {
            if (client.IsConnected)
            {
                using var disconnect = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                try { await client.DisconnectAsync(new MqttClientDisconnectOptionsBuilder().Build(), disconnect.Token); }
                catch { /* Dispose also releases the connection. */ }
            }
        }
    }
}

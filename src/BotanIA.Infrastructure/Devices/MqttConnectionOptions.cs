using MQTTnet;
using MQTTnet.Formatter;

namespace BotanIA.Infrastructure.Devices;

public static class MqttConnectionOptions
{
    public static MqttClientOptions Create(MqttOptions settings, string clientId, bool cleanSession)
    {
        var builder = new MqttClientOptionsBuilder().WithClientId(clientId)
            .WithTcpServer(settings.Host, settings.Port).WithCredentials(settings.Username, settings.Password)
            .WithCleanSession(cleanSession).WithProtocolVersion(MqttProtocolVersion.V311)
            .WithTimeout(TimeSpan.FromSeconds(10));
        // Cloud certificate validation remains enabled. Plain TCP is an explicit local override.
        if (settings.UseTls) builder.WithTlsOptions(tls => tls.UseTls());
        return builder.Build();
    }
}

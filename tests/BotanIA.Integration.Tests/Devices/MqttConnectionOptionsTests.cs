using BotanIA.Infrastructure.Devices;
using MQTTnet;
using MQTTnet.Formatter;

namespace BotanIA.Integration.Tests.Devices;

public sealed class MqttConnectionOptionsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CloudKeepsTlsByDefaultForTelemetryAndCommands(bool cleanSession)
    {
        var settings = new MqttOptions { Host = "cloud.example.com" };
        var options = MqttConnectionOptions.Create(settings, "test-client", cleanSession);
        var tcp = Assert.IsType<MqttClientTcpOptions>(options.ChannelOptions);
        Assert.True(tcp.TlsOptions.UseTls);
        Assert.Equal(cleanSession, options.CleanSession);
        Assert.Equal(MqttProtocolVersion.V311, options.ProtocolVersion);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LocalExplicitlyUsesTcpWithoutChangingTheProtocol(bool cleanSession)
    {
        var settings = new MqttOptions { Host = "127.0.0.1", Port = 1883, UseTls = false };
        var options = MqttConnectionOptions.Create(settings, "local-client", cleanSession);
        var tcp = Assert.IsType<MqttClientTcpOptions>(options.ChannelOptions);
        Assert.False(tcp.TlsOptions?.UseTls ?? false);
        Assert.Equal(cleanSession, options.CleanSession);
        Assert.Equal("local-client", options.ClientId);
        Assert.Equal(MqttProtocolVersion.V311, options.ProtocolVersion);
    }
}

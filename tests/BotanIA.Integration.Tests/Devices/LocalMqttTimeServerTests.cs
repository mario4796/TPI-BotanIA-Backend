using System.Buffers.Binary;
using System.Net;
using BotanIA.Infrastructure.Devices;

namespace BotanIA.Integration.Tests.Devices;

public sealed class LocalMqttTimeServerTests
{
    [Fact]
    public void ReplyEchoesOriginAndUsesNotebookUtc()
    {
        var request = new byte[48]; request[0] = 0x23;
        "12345678"u8.CopyTo(request.AsSpan(40));
        var received = DateTimeOffset.FromUnixTimeSeconds(1800000000).AddMilliseconds(250);
        var response = LocalMqttTimeServer.CreateResponse(request, received, received.AddMilliseconds(250));
        Assert.NotNull(response);
        Assert.Equal(48, response.Length);
        Assert.Equal(0x24, response[0]);
        Assert.Equal(request[40..48], response[24..32]);
        Assert.Equal(4008988800u, BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(40)));
        Assert.Equal(1u << 31, BinaryPrimitives.ReadUInt32BigEndian(response.AsSpan(44)));
    }

    [Fact]
    public void RejectsMalformedRequestsAndInvalidClock()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1800000000);
        Assert.Null(LocalMqttTimeServer.CreateResponse(new byte[47], now, now));
        Assert.Null(LocalMqttTimeServer.CreateResponse(new byte[48], now, now));
        var request = new byte[48]; request[0] = 0x23;
        Assert.Null(LocalMqttTimeServer.CreateResponse(request, DateTimeOffset.UnixEpoch, now));
    }

    [Theory]
    [InlineData("192.168.137.20", true)]
    [InlineData("10.10.1.2", true)]
    [InlineData("172.16.1.2", true)]
    [InlineData("172.32.1.2", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("::1", false)]
    public void OnlyAnswersLocalIpv4(string ip, bool expected) =>
        Assert.Equal(expected, LocalMqttTimeServer.IsLocalAddress(IPAddress.Parse(ip)));

    [Fact]
    public void ClockServerIsDisabledByDefault() => Assert.False(new MqttOptions().LocalTimeServerEnabled);
}

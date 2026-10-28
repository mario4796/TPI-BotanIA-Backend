using System.Text.Json;
using BotanIA.Application.Devices;

namespace BotanIA.Application.Tests.Devices;

public sealed class TelemetryValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 27, 12, 0, 0, TimeSpan.Zero);
    private static string Payload(TelemetryValues? values = null, DateTimeOffset? observed = null, long sequence = 1) =>
        JsonSerializer.Serialize(new TelemetryEnvelope(1, Guid.NewGuid(), sequence, observed ?? Now,
            "1.0.0", -65, values ?? new(22.4m, 50, 40, 70, 2000, 1200)), new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void NullChannel_IsAbsentInsteadOfZero()
    {
        var message = TelemetryValidator.Parse(Payload(new(null, null, 40, 70, 2000, 1200)), Now);
        using (message.RawPayload)
        {
            Assert.Equal(2, message.Samples.Count);
            Assert.DoesNotContain(message.Samples, s => s.Key == "temperature");
            Assert.Equal(JsonValueKind.Null, message.RawPayload.RootElement.GetProperty("readings").GetProperty("temperature").ValueKind);
        }
    }

    [Fact]
    public void OutOfRange_IsKeptAsInvalid()
    {
        var message = TelemetryValidator.Parse(Payload(new(120, 50, -1, 70, 2000, 1200)), Now);
        using (message.RawPayload)
        {
            Assert.Equal("invalid", message.Samples.Single(s => s.Key == "temperature").Quality);
            Assert.Equal("invalid", message.Samples.Single(s => s.Key == "soil_moisture").Quality);
        }
    }

    [Theory]
    [InlineData(-25)]
    [InlineData(1)]
    public void WrongTimestamp_IsRejected(int hours) =>
        Assert.Throws<DeviceException>(() => TelemetryValidator.Parse(Payload(observed: Now.AddHours(hours)), Now));

    [Theory]
    [InlineData("{}")]
    [InlineData("not-json")]
    [InlineData("null")]
    public void InvalidEnvelope_IsRejected(string payload) =>
        Assert.Throws<DeviceException>(() => TelemetryValidator.Parse(payload, Now));

    [Fact]
    public void NegativeSequence_IsRejected() =>
        Assert.Throws<DeviceException>(() => TelemetryValidator.Parse(Payload(sequence: -1), Now));

    [Fact]
    public void DecimalMinValue_IsRejectedWithoutOverflow() =>
        Assert.Throws<DeviceException>(() => TelemetryValidator.Parse(Payload(new(decimal.MinValue, 50, 40, 70, 2000, 1200)), Now));

    [Fact]
    public void Lwt_RequiresBootIdentity()
    {
        Assert.Throws<DeviceException>(() => TelemetryValidator.ParseStatus("{\"version\":1,\"status\":\"offline\"}"));
        var boot = Guid.NewGuid();
        var status = TelemetryValidator.ParseStatus($"{{\"version\":1,\"bootId\":\"{boot}\",\"status\":\"offline\"}}");
        Assert.Equal(boot, status.BootId);
    }

    [Theory]
    [InlineData(5)] // Firmware anterior: un reporte no debe interrumpir la ingestion.
    [InlineData(15)]
    [InlineData(20)]
    [InlineData(50)]
    public void Brightness_IsAcceptedAndPreserved(int brightness)
    {
        var payload = Payload().Replace("\"ledBrightness\":null", $"\"ledBrightness\":{brightness}");
        var result = TelemetryValidator.Parse(payload, Now);
        using (result.RawPayload) Assert.Equal(brightness, result.Envelope.LedBrightness);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(51)]
    public void UnsafeBrightness_IsRejected(int brightness) =>
        Assert.Throws<DeviceException>(() => TelemetryValidator.Parse(
            Payload().Replace("\"ledBrightness\":null", $"\"ledBrightness\":{brightness}"), Now));
}

using System.Text.Json.Nodes;
using BotanIA.Application.Devices;

namespace BotanIA.Application.Tests.Devices;

public sealed class DeviceTelemetryValidationTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-21T15:00:00Z");
    private static JsonNode Payload() => JsonNode.Parse(File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "device-telemetry.json")))!;
    private static ValidatedTelemetry Parse(JsonNode payload) => DeviceProtocol.Parse(payload.ToJsonString(), "esp32-botania-01", Now);

    [Fact]
    public void OneDocumentProvidesEnvironmentFourSoilsTankAndHistoricalSamples()
    {
        var report = Parse(Payload()); using var raw = report.RawPayload;
        Assert.Equal(2, report.Envelope.Version); Assert.Equal(Now, report.Envelope.ObservedAt);
        Assert.Equal(-60, report.Envelope.Rssi); Assert.Equal("3.0.0-idf-rc5", report.Envelope.FirmwareVersion);
        Assert.Equal(4, report.Report.Soil.Count); Assert.Equal(70m, report.Report.TankPercent);
        Assert.Equal(24.5m, report.Samples.Single(s => s.Key == "temperature").Value);
        Assert.Equal(61m, report.Samples.Single(s => s.Key == "air_humidity").Value);
        Assert.Equal(78m, report.Samples.Single(s => s.Key == "light").Value);
    }

    [Fact]
    public void ExistingPlantHistoryUsesExactlyTheConfiguredPumpChannel()
    {
        var payload = Payload(); payload["config"]!["pumpPlant"] = 2;
        var report = Parse(payload); using var raw = report.RawPayload;
        Assert.Equal(42m, report.Samples.Single(s => s.Key == "soil_moisture").Value);
        payload["readings"]!["soil"]![2]!["valid"] = false;
        report = Parse(payload); using var invalidRaw = report.RawPayload;
        Assert.DoesNotContain(report.Samples, s => s.Key == "soil_moisture");
    }

    [Fact]
    public void NullAndStaleEnvironmentDoesNotReuseHistoricalValues()
    {
        var payload = Payload(); payload["readings"]!["temperature"] = null; payload["readings"]!["airHumidity"] = null;
        var report = Parse(payload); using var raw = report.RawPayload;
        Assert.DoesNotContain(report.Samples, s => s.Key is "temperature" or "air_humidity");
        payload["sampleAgeMs"] = 9000;
        report = Parse(payload); using var staleRaw = report.RawPayload;
        Assert.Empty(report.Samples); Assert.Null(report.Report.TankPercent);
    }

    [Theory]
    [InlineData(-25)] [InlineData(1)]
    public void InvalidTimestampsAreRejected(int hours)
    {
        var payload = Payload(); payload["observedAt"] = Now.AddHours(hours);
        Assert.Throws<DeviceException>(() => Parse(payload));
    }

    [Theory]
    [InlineData("{}")][InlineData("null")][InlineData("not-json")]
    public void InvalidDocumentsAreRejected(string value)
        => Assert.Throws<DeviceException>(() => DeviceProtocol.Parse(value, "esp32-botania-01", Now));

    [Fact]
    public void OldWireVersionsCannotEnterTheNewPipeline()
    {
        var payload = Payload(); payload["version"] = 1;
        Assert.Throws<DeviceException>(() => Parse(payload));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ParseStatus("{\"version\":1,\"bootId\":\"9a16bdad-557f-4209-89b4-c5562df43e2a\",\"status\":\"offline\"}"));
        var status = DeviceProtocol.ParseStatus("{\"version\":2,\"bootId\":\"9a16bdad-557f-4209-89b4-c5562df43e2a\",\"status\":\"offline\"}");
        Assert.NotEqual(Guid.Empty, status.BootId);
    }

    [Theory]
    [InlineData("rssi", -128)][InlineData("sequence", -1)]
    public void InvalidMetadataIsRejected(string key, int value)
    {
        var payload = Payload(); payload[key] = value;
        Assert.Throws<DeviceException>(() => Parse(payload));
    }

    [Fact]
    public void OutOfRangeEnvironmentIsRejectedWithoutDecimalOverflow()
    {
        var payload = Payload(); payload["readings"]!["temperature"] = decimal.MinValue;
        Assert.Throws<DeviceException>(() => Parse(payload));
    }
}

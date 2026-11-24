using System.Text.Json.Nodes;
using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Devices;
using Microsoft.Extensions.Caching.Memory;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceLiveTelemetryTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-11-21T15:00:00Z");
    private static readonly Guid Boot = Guid.Parse("9a16bdad-557f-4209-89b4-c5562df43e2a");
    private static ValidatedTelemetry Telemetry(DateTimeOffset at, long sequence, decimal? value = 42, Guid? boot = null)
    {
        var root = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "device-telemetry.json")))!;
        root["observedAt"] = at; root["sequence"] = sequence; root["bootId"] = (boot ?? Boot).ToString();
        root["readings"]!["soil"]![0]!["percent"] = value;
        root["readings"]!["soil"]![0]!["valid"] = value is not null;
        return DeviceProtocol.Parse(root.ToJsonString(), "esp32-botania-01", at);
    }
    private static Device Entity(ValidatedTelemetry telemetry) => new()
    {
        ExternalId = "esp32-botania-01", CurrentBootId = telemetry.Envelope.BootId, LastSeenAt = Start,
        LastTelemetryObservedAt = telemetry.Envelope.ObservedAt, ConfigurationReceivedAt = Start,
        ReportedConfiguration = telemetry.Report.Configuration.Document.GetRawText()
    };
    private static DeviceDto Dto(Device d) => new(d.Id, d.ExternalId, "Equipo", null, null, Guid.NewGuid(), null,
        null, "online", Start, -60, [new(Guid.NewGuid(), "soil_moisture", "soil_moisture", "%", true, 15, Start, "valid", true)]);

    [Theory]
    [InlineData(1, false)] [InlineData(29, false)] [InlineData(30, true)] [InlineData(31, true)]
    public void HistoryUsesElapsedTimeInsteadOfMessageCount(int seconds, bool expected)
        => Assert.Equal(expected, DeviceLiveTelemetry.ShouldPersist(Start, Start.AddSeconds(seconds), 30));

    [Fact]
    public void FirstSampleAndLargerIntervalAreSupported()
    {
        Assert.True(DeviceLiveTelemetry.ShouldPersist(null, Start, 300));
        Assert.False(DeviceLiveTelemetry.ShouldPersist(Start, Start.AddSeconds(30), 300));
        Assert.True(DeviceLiveTelemetry.ShouldPersist(Start, Start.AddSeconds(300), 300));
    }

    [Fact]
    public void OneStreamUpdatesSensorsAndFourChannelStateWhileHistoryWaits()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions()); var live = new DeviceLiveTelemetry(memory);
        var first = Telemetry(Start, 0); using var firstRaw = first.RawPayload;
        var d = Entity(first); var dto = Dto(d); var stored = new List<int>(); DateTimeOffset? last = null;
        for (int second = 0; second <= 60; second++)
        {
            var at = Start.AddSeconds(second); var report = Telemetry(at, second, second); using var raw = report.RawPayload;
            d.LastTelemetryObservedAt = at;
            live.Update(d.Id, report, at);
            if (DeviceLiveTelemetry.ShouldPersist(last, at, 30)) { stored.Add(second); last = at; }
            var current = live.Apply(dto, d);
            Assert.Equal((decimal)second, current.Sensors[0].Value);
            Assert.Equal((decimal)second, current.State!.Soil[0].Percent);
            Assert.Equal(4, current.State.Soil.Count);
            Assert.Equal(20, current.State.Settings.LedBrightness);
        }
        Assert.Equal(new[] { 0, 30, 60 }, stored);
    }

    [Fact]
    public void MissingChannelDoesNotReuseStoredReadingAfterPayloadIsDisposed()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions()); var live = new DeviceLiveTelemetry(memory);
        var t = Telemetry(Start, 1, null); var d = Entity(t); var dto = Dto(d);
        using (t.RawPayload) live.Update(d.Id, t, Start);
        var current = live.Apply(dto, d);
        Assert.Null(current.Sensors[0].Value); Assert.False(current.Sensors[0].Available);
        Assert.Null(current.State!.Soil[0].Percent);
    }

    [Fact]
    public void OutOfOrderDuplicateAndPreviousBootMessagesCannotReplaceCurrentState()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions()); var live = new DeviceLiveTelemetry(memory);
        var t = Telemetry(Start, 10); using var raw = t.RawPayload; var d = Entity(t);
        live.Update(d.Id, t, Start);
        var old = Telemetry(Start, 9); using var oldRaw = old.RawPayload;
        Assert.False(live.Accepts(d.Id, old)); Assert.False(live.Accepts(d.Id, t));
        var next = Telemetry(Start.AddSeconds(1), 1, 45, Guid.NewGuid()); using var nextRaw = next.RawPayload;
        live.Update(d.Id, next, Start.AddSeconds(1)); Assert.False(live.Accepts(d.Id, t));
        d.CurrentBootId = next.Envelope.BootId; d.LastTelemetryObservedAt = next.Envelope.ObservedAt;
        Assert.Equal(45m, live.Apply(Dto(d), d).Sensors[0].Value);
        d.LastTelemetryObservedAt = null;
        var inactive = live.Apply(Dto(d), d);
        Assert.False(inactive.Sensors[0].Available); Assert.Empty(inactive.State!.Soil);
    }

    [Fact]
    public void RestartKeepsReportedConfigurationWithoutInventingLiveMeasurements()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions()); var live = new DeviceLiveTelemetry(memory);
        var t = Telemetry(Start, 1); using var raw = t.RawPayload; var d = Entity(t);
        var current = live.Apply(Dto(d), d);
        Assert.Null(current.State!.TelemetryAt); Assert.Empty(current.State.Soil);
        Assert.Equal(20, current.State.Settings.LedBrightness); Assert.False(current.Sensors[0].Available);
    }

    [Fact]
    public void DelayedDeliveryCannotMakeOldMeasurementsFreshForRemoteCommands()
    {
        using var memory = new MemoryCache(new MemoryCacheOptions()); var live = new DeviceLiveTelemetry(memory);
        var t = Telemetry(Start, 1); using var raw = t.RawPayload; var d = Entity(t);
        var receivedAt = Start.AddSeconds(30); live.Update(d.Id, t, receivedAt);
        var state = live.Apply(Dto(d), d).State!;
        Assert.Equal(Start, state.TelemetryAt);
        var request = new DeviceSettingsRequest(state.BootId, state.Settings.Epoch, state.Settings.Revision, new(Buzzer: false));
        Assert.Throws<DeviceException>(() => DeviceProtocol.ValidateRequest(state, request, receivedAt));
    }
}

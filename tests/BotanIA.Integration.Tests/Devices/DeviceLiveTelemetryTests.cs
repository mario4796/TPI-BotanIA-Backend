using BotanIA.Application.Devices;
using BotanIA.Infrastructure.Devices;
using Microsoft.Extensions.Caching.Memory;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceLiveTelemetryTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-11-03T15:00:00Z");

    [Theory]
    [InlineData(1, false)]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    public void HistoryUsesElapsedTimeInsteadOfMessageCount(int seconds, bool expected)
        => Assert.Equal(expected, DeviceLiveTelemetry.ShouldPersist(Start, Start.AddSeconds(seconds), 30));

    [Fact]
    public void FirstSampleAndLargerConfiguredIntervalAreSupported()
    {
        Assert.True(DeviceLiveTelemetry.ShouldPersist(null, Start, 300));
        Assert.False(DeviceLiveTelemetry.ShouldPersist(Start, Start.AddSeconds(30), 300));
        Assert.True(DeviceLiveTelemetry.ShouldPersist(Start, Start.AddSeconds(300), 300));
    }

    [Fact]
    public void EverySecondUpdatesLiveValuesWhileHistoryWaitsThirtySeconds()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var live = new DeviceLiveTelemetry(cache);
        var device = Device();
        var stored = new List<int>();
        DateTimeOffset? lastStored = null;
        for (var second = 0; second <= 60; second++)
        {
            var at = Start.AddSeconds(second);
            using var raw = System.Text.Json.JsonDocument.Parse("{}");
            var telemetry = Telemetry(at, second, second, raw);
            live.Update(device.Id, telemetry);
            if (DeviceLiveTelemetry.ShouldPersist(lastStored, at, 30))
            {
                stored.Add(second);
                lastStored = at;
            }
            var snapshot = live.Apply(device, at);
            Assert.Equal((decimal)second, snapshot.Sensors[0].Value);
            Assert.Equal(at, snapshot.Sensors[0].ObservedAt);
            Assert.True(snapshot.Sensors[0].Available);
            Assert.Equal(25, snapshot.LedBrightness);
        }
        Assert.Equal(new[] { 0, 30, 60 }, stored);
    }

    [Fact]
    public void MissingChannelDoesNotReuseStoredReadingAndDisposedPayloadIsNotNeeded()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var live = new DeviceLiveTelemetry(cache);
        var device = Device();
        using (var raw = System.Text.Json.JsonDocument.Parse("{}"))
            live.Update(device.Id, Telemetry(Start, 1, null, raw));
        var sensor = live.Apply(device, Start).Sensors.Single();
        Assert.Null(sensor.Value);
        Assert.False(sensor.Available);
    }

    [Fact]
    public void OutOfOrderMessageDoesNotReplaceLiveValueAndReactivationHidesOldCache()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var live = new DeviceLiveTelemetry(cache);
        var device = Device();
        using var raw = System.Text.Json.JsonDocument.Parse("{}");
        var latest = Telemetry(Start.AddSeconds(2), 2, 42, raw);
        live.Update(device.Id, latest);
        live.Update(device.Id, Telemetry(Start, 1, 10, raw));
        Assert.Equal(42m, live.Apply(device, latest.Envelope.ObservedAt).Sensors[0].Value);
        Assert.True(live.IsDuplicate(device.Id, latest.Envelope));
        Assert.False(live.IsDuplicate(Guid.NewGuid(), latest.Envelope));
        Assert.Same(device, live.Apply(device, null));
    }

    private static DeviceDto Device() => new(Guid.NewGuid(), "esp32-botania-01", "Maceta", null, null,
        Guid.NewGuid(), null, null, "online", Start, -60,
        [new(Guid.NewGuid(), "soil_moisture", "soil_moisture", "%", true, 15, Start, "valid", true)]);

    private static ValidatedTelemetry Telemetry(DateTimeOffset at, long sequence, decimal? value,
        System.Text.Json.JsonDocument raw) => new(
        new(1, Guid.Parse("9a16bdad-557f-4209-89b4-c5562df43e2a"), sequence, at, "1.2.0", -50,
            new(null, null, value, null, null, null), 25),
        value is null ? [] : [new("soil_moisture", value.Value, "valid")], raw);
}

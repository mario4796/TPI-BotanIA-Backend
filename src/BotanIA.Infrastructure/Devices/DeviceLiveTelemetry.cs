using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Caching.Memory;

namespace BotanIA.Infrastructure.Devices;

// One bounded live snapshot per device; raw JSON belongs to the ingestion scope.
public sealed class DeviceLiveTelemetry(IMemoryCache cache)
{
    private readonly object gate = new();
    private sealed record Entry(DeviceTelemetry Report, TelemetryEnvelope Header, TelemetrySample[] Samples,
        DateTimeOffset At, Guid[] PreviousBoots);
    private static string Key(Guid id) => $"device-live:{id}";
    public static bool ShouldPersist(DateTimeOffset? lastStoredAt, DateTimeOffset now, int intervalSeconds)
        => lastStoredAt is null || now >= lastStoredAt.Value.AddSeconds(intervalSeconds);

    public bool Accepts(Guid id, ValidatedTelemetry value)
    {
        lock (gate) return Accepts(cache.Get<Entry>(Key(id)), value);
    }
    private static bool Accepts(Entry? current, ValidatedTelemetry value) => current is null
        || (current.Header.BootId == value.Envelope.BootId
            ? value.Envelope.Sequence > current.Header.Sequence && value.Envelope.ObservedAt >= current.Header.ObservedAt
            : !current.PreviousBoots.Contains(value.Envelope.BootId) && value.Envelope.ObservedAt >= current.Header.ObservedAt);

    public void Update(Guid id, ValidatedTelemetry value, DateTimeOffset now)
    {
        lock (gate)
        {
            var current = cache.Get<Entry>(Key(id));
            if (!Accepts(current, value)) return;
            var previous = current is null ? [] : current.PreviousBoots;
            if (current is not null && current.Header.BootId != value.Envelope.BootId)
                previous = previous.Append(current.Header.BootId).TakeLast(8).ToArray();
            var effectiveAt = value.Envelope.ObservedAt < now ? value.Envelope.ObservedAt : now;
            cache.Set(Key(id), new Entry(value.Report, value.Envelope, value.Samples.ToArray(), effectiveAt, previous), TimeSpan.FromHours(24));
        }
    }

    public DeviceDto Apply(DeviceDto dto, Device device)
    {
        var live = cache.Get<Entry>(Key(device.Id));
        if (device.LastTelemetryObservedAt is null || device.CurrentBootId != live?.Header.BootId
            || device.LastTelemetryObservedAt != live?.Header.ObservedAt) live = null;
        DeviceState? state = null;
        if (device.ReportedConfiguration is not null && device.ConfigurationReceivedAt is not null)
        {
            var config = DeviceProtocol.ParseConfiguration(device.ReportedConfiguration, device.ExternalId);
            var report = live?.Header.BootId == config.BootId ? live?.Report : null;
            state = new(config.BootId, config.Settings, device.ConfigurationReceivedAt.Value,
                report is null ? null : live!.At, report?.Soil ?? [], report?.TankPercent, report?.DistanceCm,
                report?.Service ?? false, report?.Pump ?? false, report?.PumpReason, report?.PersistenceFault ?? false, report?.Watering);
        }
        return dto with
        {
            Rssi = live?.Header.Rssi ?? dto.Rssi,
            State = state,
            Sensors = dto.Sensors.Select(sensor =>
            {
                var sample = live?.Samples.FirstOrDefault(s => s.Key == sensor.SensorKey);
                return sensor with { Value = sample?.Value, ObservedAt = live?.Header.ObservedAt,
                    Quality = sample?.Quality, Available = sensor.Enabled && sample?.Quality == "valid" };
            }).ToList()
        };
    }
}

using BotanIA.Application.Devices;
using Microsoft.Extensions.Caching.Memory;

namespace BotanIA.Infrastructure.Devices;

// Solo la ultima medicion vive en memoria; el historial se muestrea en PostgreSQL.
public sealed class DeviceLiveTelemetry(IMemoryCache cache)
{
    private readonly object gate = new();
    private sealed record Snapshot(TelemetryEnvelope Envelope, TelemetrySample[] Samples);
    private static string Key(Guid id) => $"device-live:{id}";

    public static bool ShouldPersist(DateTimeOffset? lastStoredAt, DateTimeOffset now, int intervalSeconds)
        => lastStoredAt is null || now >= lastStoredAt.Value.AddSeconds(intervalSeconds);

    public bool IsDuplicate(Guid id, TelemetryEnvelope envelope)
        => cache.TryGetValue<Snapshot>(Key(id), out var current) && current is not null
            && current.Envelope.BootId == envelope.BootId && current.Envelope.Sequence == envelope.Sequence;

    public void Update(Guid id, ValidatedTelemetry telemetry)
    {
        lock (gate)
        {
            if (cache.TryGetValue<Snapshot>(Key(id), out var current) && current is not null
                && current.Envelope.ObservedAt >= telemetry.Envelope.ObservedAt) return;
            // No conservar RawPayload: el worker lo libera al terminar la ingestion.
            cache.Set(Key(id), new Snapshot(telemetry.Envelope, telemetry.Samples.ToArray()), TimeSpan.FromHours(24));
        }
    }

    public DeviceDto Apply(DeviceDto device, DateTimeOffset? latestObservedAt)
    {
        // El estado persistido tambien invalida la cache al retirar/reactivar el equipo.
        if (latestObservedAt is null || !cache.TryGetValue<Snapshot>(Key(device.Id), out var snapshot)
            || snapshot is null || snapshot.Envelope.ObservedAt != latestObservedAt) return device;
        return device with
        {
            Rssi = snapshot.Envelope.Rssi,
            LedBrightness = snapshot.Envelope.LedBrightness,
            Sensors = device.Sensors.Select(sensor =>
            {
                var sample = snapshot.Samples.FirstOrDefault(s => s.Key == sensor.SensorKey);
                return sensor with
                {
                    Value = sample?.Value,
                    ObservedAt = snapshot.Envelope.ObservedAt,
                    Quality = sample?.Quality,
                    Available = sensor.Enabled && sample?.Quality == "valid"
                };
            }).ToList()
        };
    }
}

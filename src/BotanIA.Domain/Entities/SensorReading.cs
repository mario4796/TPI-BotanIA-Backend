using System.Text.Json;

namespace BotanIA.Domain.Entities;

public class SensorReading
{
    public long Id { get; set; }
    public Guid DeviceSensorId { get; set; }
    public long? TelemetryMessageId { get; set; }
    public DateTimeOffset ObservedAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; } = DateTimeOffset.UtcNow;
    public decimal Value { get; set; }
    public string Quality { get; set; } = "valid";
    public JsonDocument? RawPayload { get; set; }
}

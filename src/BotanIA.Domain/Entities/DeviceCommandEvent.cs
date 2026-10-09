using System.Text.Json;

namespace BotanIA.Domain.Entities;

public class DeviceCommandEvent
{
    public long Id { get; set; }
    public Guid CommandId { get; set; }
    public string EventType { get; set; } = null!;
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;
    public JsonDocument? Details { get; set; }
}
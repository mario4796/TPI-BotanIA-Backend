using System.Text.Json;

namespace BotanIA.Domain.Entities;

public class DeviceCommand
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DeviceId { get; set; }
    public Guid? PlantId { get; set; }
    public Guid? RequestedByUserId { get; set; }
    public string CommandType { get; set; } = null!;
    public string Source { get; set; } = "user";
    public JsonDocument Parameters { get; set; } = null!;
    public int? RequestedDurationSeconds { get; set; }
    public string Status { get; set; } = "requested";
    public DateTimeOffset RequestedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
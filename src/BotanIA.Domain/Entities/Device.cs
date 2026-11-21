namespace BotanIA.Domain.Entities;

public class Device
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public Guid LocationId { get; set; }
    public Guid? LocationAreaId { get; set; }
    public string ExternalId { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Model { get; set; }
    public string? FirmwareVersion { get; set; }
    public string Status { get; set; } = "provisioning";
    public DateTimeOffset? LastSeenAt { get; set; }
    public Guid? CurrentBootId { get; set; }
    public DateTimeOffset? LastTelemetryObservedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RetiredAt { get; set; }
    // Versioned device document, including local calibration. ACK only after durable storage.
    public string? ReportedConfiguration { get; set; }
    public DateTimeOffset? ConfigurationReceivedAt { get; set; }
}

namespace BotanIA.Domain.Entities;

public class PlantPhoto
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public string StorageKey { get; set; } = null!;
    public string Kind { get; set; } = "progress";
    public string? AltText { get; set; }
    public DateTimeOffset? CapturedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ArchivedAt { get; set; }
    public string? HealthStatus { get; set; }
    public string? HealthSummary { get; set; }
}
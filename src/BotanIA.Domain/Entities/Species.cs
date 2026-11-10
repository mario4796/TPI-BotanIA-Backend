namespace BotanIA.Domain.Entities;

public class Species
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? ScientificName { get; set; }
    public string CommonName { get; set; } = null!;
    public string? Category { get; set; }
    public string? Description { get; set; }
    public int? BaseWateringIntervalHours { get; set; }
    public string? WateringDemand { get; set; }
    public string? WateringCriterion { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
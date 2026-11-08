namespace BotanIA.Domain.Entities;

public sealed class InterestItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public string CommonName { get; set; } = null!;
    public string? ScientificName { get; set; }
    public string? Category { get; set; }
    public string Confidence { get; set; } = "baja";
    public string? Habit { get; set; }
    public string? VisualDiagnosis { get; set; }
    public string WaterDemand { get; set; } = "desconocida";
    public string? RecommendedLight { get; set; }
    public string? RecommendedSubstrate { get; set; }
    public string? WateringCriteria { get; set; }
    public string[] Warnings { get; set; } = [];
    public string? PhotoStorageKey { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

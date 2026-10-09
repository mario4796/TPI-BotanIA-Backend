namespace BotanIA.Domain.Entities;

public class CareEvent //El cuidado que sí ocurrió: riego, fertilización, a mano o desde el dispositivo.
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public Guid? PerformedByUserId { get; set; }
    public Guid? RelatedCommandId { get; set; }
    public string CareType { get; set; } = null!;
    public decimal? Amount { get; set; }
    public string? Unit { get; set; }
    public string? Notes { get; set; }
    public string Source { get; set; } = "manual";
    public DateTimeOffset OccurredAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
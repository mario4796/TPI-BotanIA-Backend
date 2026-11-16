namespace BotanIA.Domain.Entities;

public class PlantObservation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public Guid HealthAssessmentId { get; set; }
    public Guid AuthorUserId { get; set; }
    public string Note { get; set; } = null!;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
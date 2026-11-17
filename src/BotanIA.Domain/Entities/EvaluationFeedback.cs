namespace BotanIA.Domain.Entities;

public class EvaluationFeedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid EvaluationId { get; set; }
    public Guid AuthorUserId { get; set; }
    public Guid LocationId { get; set; }
    public Guid? PlantId { get; set; }
    public string? Usefulness { get; set; }
    public string? ActionTaken { get; set; }
    public string? Observation { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

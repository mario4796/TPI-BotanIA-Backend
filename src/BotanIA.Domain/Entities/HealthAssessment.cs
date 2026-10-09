namespace BotanIA.Domain.Entities;

public class HealthAssessment //El resultado sobre la planta: sana, estrés leve, crítica
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public Guid? AiRunId { get; set; }
    public string HealthStatus { get; set; } = null!;
    public string Summary { get; set; } = null!;
    public string Source { get; set; } = null!;
    public decimal? Confidence { get; set; }
    public DateTimeOffset AssessedAt { get; set; } = DateTimeOffset.UtcNow;
}
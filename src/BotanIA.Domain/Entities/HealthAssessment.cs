namespace BotanIA.Domain.Entities;

public class HealthAssessment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public Guid? AiRunId { get; set; }
    public Guid? PhotoId { get; set; }
    public string HealthStatus { get; set; } = null!;
    public string Summary { get; set; } = null!;
    public string Source { get; set; } = null!;
    public string? ConditionLabel { get; set; }
    public string? ConditionCode { get; set; }
    public string? TriggerCode { get; set; }
    public decimal? SoilMoisture { get; set; }
    public decimal? LightPercent { get; set; }
    public decimal? TemperatureC { get; set; }
    public decimal? Confidence { get; set; }
    public DateTimeOffset AssessedAt { get; set; } = DateTimeOffset.UtcNow;
}
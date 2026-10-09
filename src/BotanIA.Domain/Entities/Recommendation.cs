using System.Text.Json;

namespace BotanIA.Domain.Entities;

public class Recommendation //Qué hacer con evaluación
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlantId { get; set; }
    public Guid? HealthAssessmentId { get; set; }
    public string Priority { get; set; } = null!;
    public string ActionType { get; set; } = null!;
    public string Reason { get; set; } = null!;
    public string? EvidenceSummary { get; set; }
    public JsonDocument? Evidence { get; set; }
    public string? Instructions { get; set; }
    public string Status { get; set; } = "active";
    public DateTimeOffset? ReviewAfter { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
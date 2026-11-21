using System.Text.Json;

namespace BotanIA.Domain.Entities;

public class AiRun //modelo: identificar especie, diagnosticar o hacer seguimiento, con proveedor, estado y el JSON validado
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? PlantId { get; set; }
    public Guid? LocationId { get; set; }
    public string Purpose { get; set; } = null!;
    public string Provider { get; set; } = null!;
    public string Model { get; set; } = null!;
    public string? ModelVersion { get; set; }
    public string Status { get; set; } = "requested";
    public decimal? Confidence { get; set; }
    public JsonDocument? ValidatedResult { get; set; }
    public JsonDocument? ContextSnapshotJson { get; set; }
    public string? ContextHash { get; set; }
    public string? PromptVersion { get; set; }
    public string? ContextVersion { get; set; }
    public string? ErrorCode { get; set; }
    public DateTimeOffset RequestedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAt { get; set; }
}
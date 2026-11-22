namespace BotanIA.Domain.Entities;

/// <summary>Catálogo normalizado de afecciones visuales comunes de plantas (plagas, enfermedades fúngicas y factores abióticos).</summary>
public class PlantCondition
{
    public string Code { get; set; } = null!;
    public string DisplayName { get; set; } = null!;
    public string Kind { get; set; } = null!;
    public bool IsOutbreakEligible { get; set; }
    public string VisualHint { get; set; } = null!;
    public string AffectedCategories { get; set; } = string.Empty;
    public string EnvironmentScope { get; set; } = string.Empty;
    public string PreventiveTips { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

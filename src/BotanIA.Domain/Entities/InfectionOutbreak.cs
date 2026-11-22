namespace BotanIA.Domain.Entities;

/// <summary>Resumen agregado y anónimo de un posible foco de infección/plaga detectado en una localidad.</summary>
public class InfectionOutbreak
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string LocalityGeorefId { get; set; } = null!;
    public string ProvinceGeorefId { get; set; } = null!;
    public string LocalityName { get; set; } = null!;
    public string ProvinceName { get; set; } = null!;
    public string ConditionCode { get; set; } = null!;
    public int AffectedUsersCount { get; set; }
    public int CasesCount { get; set; }
    public string? PrimarySpeciesName { get; set; }
    public string? WeatherContext { get; set; }
    public string Status { get; set; } = "active";
    public DateTimeOffset WindowStart { get; set; }
    public DateTimeOffset DetectedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastCaseAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

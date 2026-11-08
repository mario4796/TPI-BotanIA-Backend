namespace BotanIA.Domain.Entities;

public class Plant
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }
    public Guid? SpeciesId { get; set; }
    public Guid LocationId { get; set; }
    public Guid? LocationAreaId { get; set; }
    public string Name { get; set; } = null!;
    public string LifecycleStage { get; set; } = "mature";
    public string? Environment { get; set; }
    public string? PotType { get; set; }
    public decimal? PotVolumeLiters { get; set; }
    public int? CalculatedWateringIntervalHours { get; set; }
    public string WateringSource { get; set; } = "catalog";
    public DateOnly? AcquiredAt { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset? SeedlingStartedAt { get; set; }
    public DateTimeOffset? CotyledonsUnfoldedAt { get; set; }
    public DateTimeOffset? TrueLeavesAppearedAt { get; set; }
    public DateTimeOffset? StemHardenedAt { get; set; }
    public DateTimeOffset? TransplantedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ArchivedAt { get; set; }

    public void Archive()
    {
        ArchivedAt = DateTimeOffset.UtcNow;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void Unarchive()
    {
        ArchivedAt = null;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

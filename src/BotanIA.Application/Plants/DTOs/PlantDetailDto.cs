namespace BotanIA.Application.Plants.DTOs;

public record PlantPhotoDto(
    Guid Id,
    string StorageKey,
    string Kind,
    string? AltText,
    DateTimeOffset? CapturedAt,
    string? HealthStatus,
    string? HealthSummary
);

public record PlantDetailDto(
    Guid Id,
    Guid OwnerUserId,
    string Name,
    string LifecycleStage,
    string? Environment,
    string? PotType,
    decimal? PotVolumeLiters,
    DateOnly? AcquiredAt,
    string? Notes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    // Especie
    Guid? SpeciesId,
    string? SpeciesCommonName,
    string? SpeciesScientificName,
    string? SpeciesCategory,
    string? SpeciesDescription,
    // Ubicación
    Guid? LocationId,
    string? LocationName,
    string? LocationCity,
    // Galería de fotos
    IReadOnlyList<PlantPhotoDto> Photos
);

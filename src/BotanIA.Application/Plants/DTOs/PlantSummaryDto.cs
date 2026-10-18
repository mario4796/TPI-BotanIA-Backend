namespace BotanIA.Application.Plants.DTOs;

public record PlantSummaryDto(
    Guid Id,
    string Name,
    string? SpeciesCommonName,
    string? SpeciesScientificName,
    string? SpeciesCategory,
    string? LocationName,
    string LifecycleStage,
    string? Environment,
    string? PotType,
    decimal? PotVolumeLiters,
    string? PhotoStorageKey,
    DateOnly? AcquiredAt,
    DateTimeOffset CreatedAt
);

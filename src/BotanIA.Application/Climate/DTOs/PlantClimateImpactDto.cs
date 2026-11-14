namespace BotanIA.Application.Climate.DTOs;

public sealed record PlantClimateImpactDto(
    Guid PlantId,
    string PlantName,
    string? SpeciesCommonName,
    string? SpeciesScientificName,
    string? LocationName,
    string? Environment,
    string? PhotoStorageKey,
    string Priority,
    string Title,
    string Reason,
    string Action);

public sealed record PlantClimateCandidateDto(
    Guid PlantId,
    Guid OwnerUserId,
    string PlantName,
    string? SpeciesCommonName,
    string? SpeciesScientificName,
    string? LocationName,
    string? Environment,
    string LifecycleStage,
    string? PhotoStorageKey);
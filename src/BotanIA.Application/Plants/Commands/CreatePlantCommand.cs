using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Commands;

public sealed record CreatePlantCommand(
    Guid OwnerUserId,
    string Name,
    string CommonName,
    string? ScientificName,
    string? Category,
    string LifecycleStage,
    string? Environment,
    string? PotType,
    decimal? PotVolumeLiters,
    DateOnly? AcquiredAt,
    string? Notes,
    Guid LocationId,
    Guid? LocationAreaId,
    string? LocationName,
    Stream? Photo,
    string? PhotoContentType,
    PlantIdentificationResult? IdentificationResult = null
);

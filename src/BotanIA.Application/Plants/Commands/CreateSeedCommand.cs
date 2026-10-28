namespace BotanIA.Application.Plants.Commands;

public sealed record CreateSeedCommand(
    Guid OwnerUserId,
    string CommonName,
    string? ScientificName,
    Guid LocationId,
    Guid? LocationAreaId,
    string LocationName,
    string Environment,
    string? PotType,
    DateOnly? AcquiredAt,
    string? Notes,
    int Quantity
);

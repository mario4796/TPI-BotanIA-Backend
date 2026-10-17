namespace BotanIA.Application.Plants.Commands;

public sealed record CreateSeedCommand(
    Guid OwnerUserId,
    string CommonName,
    string? ScientificName,
    string LocationName,
    string Environment,
    string? PotType,
    DateOnly? AcquiredAt,
    string? Notes,
    int Quantity
);
namespace BotanIA.Application.Locations;

public sealed record LocationAreaDto(
    Guid Id,
    Guid LocationId,
    string Name,
    string? AreaType,
    string? Exposure);

public sealed record CreateLocationAreaRequest(
    string Name,
    string? AreaType = null,
    string? Exposure = null);

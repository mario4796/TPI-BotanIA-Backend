namespace BotanIA.Application.Locations;

public interface ILocationAreaService
{
    Task<IReadOnlyList<LocationAreaDto>> GetMineByLocationAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<LocationAreaDto> CreateAsync(
        Guid locationId,
        Guid userId,
        CreateLocationAreaRequest request,
        CancellationToken cancellationToken = default);
}

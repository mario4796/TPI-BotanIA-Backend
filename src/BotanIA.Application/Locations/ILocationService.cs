namespace BotanIA.Application.Locations;

public interface ILocationService
{
    Task<IReadOnlyList<LocationDto>> GetMineAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<LocationDto?> GetOwnedAsync(Guid locationId, Guid userId, CancellationToken cancellationToken = default);
    Task<LocationDto> CreateAsync(Guid userId, CreateLocationRequest request, CancellationToken cancellationToken = default);
    Task<LocationDto?> UpdateAsync(Guid locationId, Guid userId, UpdateLocationRequest request, CancellationToken cancellationToken = default);
    Task<bool> SetDefaultAsync(Guid locationId, Guid userId, CancellationToken cancellationToken = default);
}

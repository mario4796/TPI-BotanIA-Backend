using BotanIA.Domain.Entities;

namespace BotanIA.Application.Locations;

public interface ILocationRepository
{
    Task<Location?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IEnumerable<Location>> GetAllByUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default);
    Task<Location?> GetByOwnerAndNameAsync(Guid ownerUserId, string name, CancellationToken cancellationToken = default);
    Task AddAsync(Location location, CancellationToken cancellationToken = default);
}
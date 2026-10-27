using BotanIA.Domain.Entities;

namespace BotanIA.Application.Locations;

public interface ILocationAreaRepository
{
    Task<IEnumerable<LocationArea>> GetAllByUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default);
    Task<IEnumerable<LocationArea>> GetAllByLocationIdAndUserIdAsync(Guid locationId, Guid ownerUserId, CancellationToken cancellationToken = default);
}
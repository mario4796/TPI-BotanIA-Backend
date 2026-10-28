using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Locations;

public class LocationAreaRepository : ILocationAreaRepository
{
    private readonly BotanIADbContext _db;

    public LocationAreaRepository(BotanIADbContext db) => _db = db;

    public async Task<IEnumerable<LocationArea>> GetAllByUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        return await _db.LocationAreas
            .Where(area => _db.Locations.Any(loc => loc.Id == area.LocationId && loc.OwnerUserId == ownerUserId))
            .Where(area => area.ArchivedAt == null)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<LocationArea>> GetAllByLocationIdAndUserIdAsync(Guid locationId, Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        return await _db.LocationAreas
            .Where(area => area.LocationId == locationId)
            .Where(area => _db.Locations.Any(loc => loc.Id == locationId && loc.OwnerUserId == ownerUserId))
            .Where(area => area.ArchivedAt == null)
            .ToListAsync(cancellationToken);
    }

    public Task<LocationArea?> GetByNameAndLocationAsync(
        Guid locationId,
        string name,
        CancellationToken cancellationToken = default) =>
        _db.LocationAreas.FirstOrDefaultAsync(
            area => area.LocationId == locationId
                && area.ArchivedAt == null
                && area.Name.ToLower() == name.ToLower(),
            cancellationToken);

    public async Task AddAsync(LocationArea area, CancellationToken cancellationToken = default) =>
        await _db.LocationAreas.AddAsync(area, cancellationToken);
}
using BotanIA.Application.Locations;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Locations;

public sealed class LocationRepository : ILocationRepository
{
    private readonly BotanIADbContext _db;

    public LocationRepository(BotanIADbContext db) => _db = db;

    public Task<Location?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Locations.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IEnumerable<Location>> GetAllByUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
            => await _db.Locations
                .Where(l => l.OwnerUserId == ownerUserId)
                .ToListAsync(cancellationToken);
    public Task<Location?> GetByIdAndOwnerAsync(Guid id, Guid ownerUserId, CancellationToken cancellationToken = default)
        => _db.Locations.FirstOrDefaultAsync(
            x => x.Id == id && x.OwnerUserId == ownerUserId && x.ArchivedAt == null,
            cancellationToken);

    public Task<Location?> GetDefaultByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
        => _db.Locations.FirstOrDefaultAsync(
            x => x.OwnerUserId == ownerUserId && x.IsDefault && x.ArchivedAt == null,
            cancellationToken);

    public async Task<IReadOnlyList<Location>> ListByOwnerAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default) =>
        await _db.Locations
            .Where(x => x.OwnerUserId == ownerUserId && x.ArchivedAt == null)
            .OrderByDescending(x => x.IsDefault)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken);

    public Task<Location?> GetByOwnerAndNameAsync(
        Guid ownerUserId,
        string name,
        CancellationToken cancellationToken = default)
        => _db.Locations.FirstOrDefaultAsync(
            x => x.OwnerUserId == ownerUserId && x.ArchivedAt == null && x.Name.ToLower() == name.ToLower(),
            cancellationToken);

    public async Task AddAsync(Location location, CancellationToken cancellationToken = default)
        => await _db.Locations.AddAsync(location, cancellationToken);
}

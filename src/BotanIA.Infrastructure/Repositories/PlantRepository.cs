using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories;

public sealed class PlantRepository : IPlantRepository
{
    private readonly BotanIADbContext _db;

    public PlantRepository(BotanIADbContext db) => _db = db;

    public Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Plants.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PlantSummaryDto>> GetSummariesByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants
            where plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            orderby plant.CreatedAt descending
            select new PlantSummaryDto(
                plant.Id,
                plant.Name,
                s != null ? s.CommonName : null,
                s != null ? s.ScientificName : null,
                l != null ? l.Name : null,
                plant.LifecycleStage,
                plant.Environment,
                plant.PotType,
                plant.PotVolumeLiters,
                _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.StorageKey)
                    .FirstOrDefault(),
                plant.AcquiredAt,
                plant.CreatedAt
            )
        ).ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Plant plant, CancellationToken cancellationToken = default)
        => await _db.Plants.AddAsync(plant, cancellationToken);
}

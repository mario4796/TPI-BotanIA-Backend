using BotanIA.Application.Plants;
using BotanIA.Application.Climate;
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

    public async Task<PlantDetailDto?> GetDetailByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plantData = await (
            from plant in _db.Plants
            where plant.Id == plantId && plant.OwnerUserId == userId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            select new
            {
                Plant = plant,
                Species = s,
                Location = l
            }
        ).FirstOrDefaultAsync(cancellationToken);

        if (plantData is null)
        {
            return null;
        }

        var photos = await _db.PlantPhotos
            .Where(photo => photo.PlantId == plantId)
            .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
            .Select(photo => new PlantPhotoDto(
                photo.Id,
                photo.StorageKey,
                photo.Kind,
                photo.AltText,
                photo.CapturedAt
            ))
            .ToListAsync(cancellationToken);

        return new PlantDetailDto(
            plantData.Plant.Id,
            plantData.Plant.OwnerUserId,
            plantData.Plant.Name,
            plantData.Plant.LifecycleStage,
            plantData.Plant.Environment,
            plantData.Plant.PotType,
            plantData.Plant.PotVolumeLiters,
            plantData.Plant.AcquiredAt,
            plantData.Plant.Notes,
            plantData.Plant.CreatedAt,
            plantData.Plant.UpdatedAt,
            plantData.Species != null ? plantData.Species.Id : null,
            plantData.Species != null ? plantData.Species.CommonName : null,
            plantData.Species != null ? plantData.Species.ScientificName : null,
            plantData.Species != null ? plantData.Species.Category : null,
            plantData.Species != null ? plantData.Species.Description : null,
            plantData.Location != null ? plantData.Location.Id : null,
            plantData.Location != null ? plantData.Location.Name : null,
            plantData.Location != null ? plantData.Location.City : null,
            photos
        );
    }

    public async Task AddAsync(Plant plant, CancellationToken cancellationToken = default)
        => await _db.Plants.AddAsync(plant, cancellationToken);

    public async Task<IReadOnlyList<PlantClimateCandidateDto>> GetClimateCandidatesByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants
            where plant.LocationId == locationId && plant.ArchivedAt == null
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            join location in _db.Locations on plant.LocationId equals location.Id
            select new PlantClimateCandidateDto(
                plant.Id,
                plant.Name,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                location.Name,
                plant.Environment)
        ).ToListAsync(cancellationToken);
    }
}

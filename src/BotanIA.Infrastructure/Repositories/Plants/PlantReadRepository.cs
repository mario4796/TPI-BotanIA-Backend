using BotanIA.Application.Climate;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed partial class PlantReadRepository : IPlantReadRepository
{
    private readonly BotanIADbContext _db;

    public PlantReadRepository(BotanIADbContext db) => _db = db;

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
                s != null ? s.Category : null,
                l != null ? l.Name : null,
                plant.LifecycleStage,
                plant.Environment,
                plant.PotType,
                plant.PotVolumeLiters,
                _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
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
            .Where(photo => photo.PlantId == plantId && photo.ArchivedAt == null)
            .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
            .Select(photo => new PlantPhotoDto(
                photo.Id,
                photo.StorageKey,
                photo.Kind,
                photo.AltText,
                photo.CapturedAt ?? photo.CreatedAt,
                photo.HealthStatus ?? (photo.Kind == "profile" ? "healthy" : null),
                photo.HealthSummary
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

    public Task<string?> GetLifecycleStageAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _db.Plants
            .Where(p => p.Id == plantId && p.OwnerUserId == userId && p.ArchivedAt == null)
            .Select(p => p.LifecycleStage)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default,
        Guid? locationId = null)
    {
        var items = await BuildCatalogQuery(userId, locationId: locationId)
            .ToListAsync(cancellationToken);

        return items.Select(PlantReadMappers.ToCatalogItemDto).ToList();
    }

    public async Task<PlantCatalogItemDto?> GetCatalogItemByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var item = await BuildCatalogQuery(userId, plantId: plantId)
            .FirstOrDefaultAsync(cancellationToken);

        return item is null ? null : PlantReadMappers.ToCatalogItemDto(item);
    }

    private IQueryable<PlantReadMappers.CatalogProjection> BuildCatalogQuery(
        Guid userId,
        Guid? locationId = null,
        Guid? plantId = null)
    {
        return
            from plant in _db.Plants
            where plant.OwnerUserId == userId
                  && plant.ArchivedAt == null
                  && (!locationId.HasValue || plant.LocationId == locationId.Value)
                  && (!plantId.HasValue || plant.Id == plantId.Value)
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from s in speciesGroup.DefaultIfEmpty()
            join loc in _db.Locations on plant.LocationId equals loc.Id into locGroup
            from l in locGroup.DefaultIfEmpty()
            orderby plant.CreatedAt descending
            select new PlantReadMappers.CatalogProjection(
                plant,
                s,
                l,
                _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .FirstOrDefault(),
                _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.HealthStatus ?? (photo.Kind == "profile" ? "healthy" : null))
                    .FirstOrDefault(),
                _db.PlantTasks
                    .Where(t => t.PlantId == plant.Id && t.Status == "pending" && t.ActionType == "water")
                    .OrderBy(t => t.DueAt)
                    .Select(t => t.DueAt)
                    .FirstOrDefault(),
                (
                    from a in _db.DevicePlantAssignments
                    where a.PlantId == plant.Id && a.UnassignedAt == null
                    join sensor in _db.DeviceSensors on a.DeviceId equals sensor.DeviceId
                    where sensor.SensorKey == "soil_moisture_" + (a.Channel + 1)
                    join reading in _db.SensorReadings on sensor.Id equals reading.DeviceSensorId
                    where reading.ObservedAt >= a.AssignedAt && reading.Quality == "valid"
                    orderby reading.ObservedAt descending
                    select (decimal?)reading.Value
                ).FirstOrDefault()
            );
    }

    public async Task<IReadOnlyList<PlantClimateCandidateDto>> GetClimateCandidatesByLocationIdAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await (
            from plant in _db.Plants
            where plant.LocationId == locationId
                  && plant.OwnerUserId == userId
                  && plant.ArchivedAt == null
                  && plant.LifecycleStage != "seed"
            join species in _db.Species on plant.SpeciesId equals species.Id into speciesGroup
            from species in speciesGroup.DefaultIfEmpty()
            join location in _db.Locations on plant.LocationId equals location.Id
            select new PlantClimateCandidateDto(
                plant.Id,
                plant.OwnerUserId,
                plant.Name,
                species != null ? species.CommonName : null,
                species != null ? species.ScientificName : null,
                location.Name,
                plant.Environment,
                plant.LifecycleStage,
                _db.PlantPhotos
                    .Where(photo => photo.PlantId == plant.Id && photo.ArchivedAt == null)
                    .OrderByDescending(photo => photo.CapturedAt ?? photo.CreatedAt)
                    .Select(photo => photo.StorageKey)
                    .FirstOrDefault())
        ).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<Plant>> GetPlantsByLocationAreaId(
        Guid locationAreaId,
        CancellationToken cancellationToken = default)
    {
        return await _db.Plants
            .Where(p => p.LocationAreaId == locationAreaId && p.ArchivedAt == null)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksByUserIdAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        return await _db.PlantTasks
            .Where(task => task.Status != "cancelled" && task.DueAt.HasValue)
            .Join(
                _db.Plants.Where(plant => plant.OwnerUserId == userId && plant.ArchivedAt == null),
                task => task.PlantId,
                plant => plant.Id,
                (task, plant) => new { Task = task, Plant = plant })
            .Where(item =>
                (!from.HasValue || item.Task.DueAt >= from)
                && (!to.HasValue || item.Task.DueAt <= to)
                && (item.Task.ActionType == "water"
                    || (item.Task.ActionType == "diagnosis"
                        && item.Plant.LifecycleStage != "seed"
                        && item.Plant.LifecycleStage != "seedling")))
            .OrderBy(item => item.Task.DueAt)
            .Select(item => new PlantTaskListItemDto(
                item.Task.Id,
                item.Plant.Id,
                item.Plant.Name,
                item.Task.ActionType,
                item.Task.Title,
                item.Task.Instructions,
                item.Task.Status,
                item.Task.DueAt))
            .Take(100)
            .ToListAsync(cancellationToken);
    }
}

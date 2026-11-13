using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class SeedlingLifecycleService : ISeedlingLifecycleService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IPlantReadRepository _plantReadRepository;
    private readonly ISpeciesRepository _speciesRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly ILocationAreaRepository _locationAreaRepository;
    private readonly IPlantPhotoRepository _plantPhotoRepository;
    private readonly IPlantPhotoStorage _plantPhotoStorage;
    private readonly IPlantTaskRepository _plantTaskRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public SeedlingLifecycleService(
        IPlantRepository plantRepository,
        IPlantReadRepository plantReadRepository,
        ISpeciesRepository speciesRepository,
        ILocationRepository locationRepository,
        ILocationAreaRepository locationAreaRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IPlantTaskRepository plantTaskRepository,
        INotificationRepository notificationRepository,
        IUnitOfWork unitOfWork)
    {
        _plantRepository = plantRepository;
        _plantReadRepository = plantReadRepository;
        _speciesRepository = speciesRepository;
        _locationRepository = locationRepository;
        _locationAreaRepository = locationAreaRepository;
        _plantPhotoRepository = plantPhotoRepository;
        _plantPhotoStorage = plantPhotoStorage;
        _plantTaskRepository = plantTaskRepository;
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<SeedSheetDataDto> CreateSeedAsync(
        CreateSeedCommand command,
        CancellationToken cancellationToken = default)
    {
        var location = await PlantSetupHelper.ValidateLocationAndAreaAsync(
            _locationRepository,
            _locationAreaRepository,
            command.LocationId,
            command.LocationAreaId,
            command.OwnerUserId,
            cancellationToken);

        var scientificName = PlantSetupHelper.NormalizeUnidentified(command.ScientificName);
        var species = scientificName is null
            ? null
            : await _speciesRepository.GetByScientificNameAsync(scientificName, cancellationToken);

        if (species is null)
        {
            species = new Species
            {
                ScientificName = scientificName,
                CommonName = command.CommonName.Trim(),
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _speciesRepository.AddAsync(species, cancellationToken);
        }

        var plant = new Plant
        {
            OwnerUserId = command.OwnerUserId,
            SpeciesId = species.Id,
            LocationId = location.Id,
            LocationAreaId = command.LocationAreaId,
            Name = command.CommonName.Trim(),
            LifecycleStage = "seed",
            Environment = command.Environment,
            PotType = string.IsNullOrWhiteSpace(command.PotType) ? null : command.PotType.Trim(),
            AcquiredAt = command.AcquiredAt ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Notes = string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim(),
            UpdatedAt = DateTimeOffset.UtcNow
        };
        var wateringFrequency = WateringFrequencyCalculator.Calculate(species, plant);
        plant.CalculatedWateringIntervalHours = wateringFrequency.IntervalHours;
        plant.WateringSource = wateringFrequency.Source;

        await _plantRepository.AddAsync(plant, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSeedSheet(
            plant,
            species.ScientificName,
            location.Name,
            command.Quantity,
            regadaHoy: false);
    }

    public async Task<PlantCatalogItemDto?> ConvertSeedToPlantAsync(
        Guid seedId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(seedId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        if (string.Equals(plant.LifecycleStage, "seed", StringComparison.OrdinalIgnoreCase))
        {
            plant.LifecycleStage = "seedling";
            plant.SeedlingStartedAt = DateTimeOffset.UtcNow;
            plant.UpdatedAt = DateTimeOffset.UtcNow;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await _plantReadRepository.GetCatalogItemByIdAsync(seedId, userId, cancellationToken);
    }

    public async Task<bool> ConfirmSeedWateringAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        var careEvent = new CareEvent
        {
            Id = Guid.NewGuid(),
            PlantId = plant.Id,
            CareType = "watering",
            OccurredAt = now,
            Notes = "Confirmación de humedad de sustrato"
        };

        await _plantRepository.AddCareEventAsync(careEvent, cancellationToken);

        var task = await _plantTaskRepository.GetNextPendingAsync(plantId, "water", cancellationToken);
        if (task is not null)
        {
            task.Status = "completed";
            task.CompletedAt = now;
            task.CompletedByCareEventId = careEvent.Id;
            task.UpdatedAt = now;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        if (task is not null)
        {
            await _notificationRepository.ResolveTaskNotificationAsync(task.Id, now, cancellationToken);
        }

        return true;
    }

    public async Task<SeedlingSheetDataDto?> UploadSeedlingPhotoAsync(
        Guid plantId,
        Guid userId,
        Stream imageStream,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var storageKey = await _plantPhotoStorage.SaveAsync(imageStream, contentType, cancellationToken);

        var photoRecord = new PlantPhoto
        {
            PlantId = plant.Id,
            StorageKey = storageKey,
            Kind = "profile",
            AltText = plant.Name,
            CreatedAt = DateTimeOffset.UtcNow,
            CapturedAt = DateTimeOffset.UtcNow
        };

        await _plantPhotoRepository.AddAsync(photoRecord, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return await _plantReadRepository.GetSeedlingSheetByIdAsync(plantId, userId, cancellationToken);
    }

    public async Task<bool> SetSeedlingMilestoneAsync(
        Guid plantId,
        Guid userId,
        string milestone,
        bool completed,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return false;
        }

        if (!string.Equals(plant.LifecycleStage, "seedling", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Los hitos de desarrollo solo están disponibles para seedling.");
        }

        var completedAt = completed ? DateTimeOffset.UtcNow : (DateTimeOffset?)null;
        switch (milestone)
        {
            case "cotyledons":
                plant.CotyledonsUnfoldedAt = completedAt;
                break;
            case "true-leaves":
                plant.TrueLeavesAppearedAt = completedAt;
                break;
            case "hardened-stem":
                plant.StemHardenedAt = completedAt;
                break;
            default:
                throw new InvalidOperationException("El hito de desarrollo no es válido.");
        }

        plant.UpdatedAt = DateTimeOffset.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> TransplantPlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return false;
        }

        if (!string.Equals(plant.LifecycleStage, "seedling", StringComparison.OrdinalIgnoreCase))
        {
            if (plant.TransplantedAt.HasValue)
            {
                return true;
            }
            throw new InvalidOperationException("Solo se puede registrar el trasplante de una planta en estado 'seedling'.");
        }

        if (!plant.CotyledonsUnfoldedAt.HasValue
            || !plant.TrueLeavesAppearedAt.HasValue
            || !plant.StemHardenedAt.HasValue)
        {
            throw new InvalidOperationException("Para registrar el trasplante, primero debés marcar los tres hitos de desarrollo de la planta.");
        }

        plant.TransplantedAt = DateTimeOffset.UtcNow;
        plant.LifecycleStage = "juvenile";
        plant.UpdatedAt = DateTimeOffset.UtcNow;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static SeedSheetDataDto ToSeedSheet(
        Plant plant,
        string? scientificName,
        string ubicacion,
        int cantidad,
        bool regadaHoy)
    {
        return new SeedSheetDataDto(
            plant.Id,
            plant.Name,
            scientificName ?? "Sin identificar",
            "/plants/seedling.png",
            (plant.AcquiredAt ?? DateOnly.FromDateTime(plant.CreatedAt.UtcDateTime)).ToString("yyyy-MM-dd"),
            ubicacion,
            14,
            regadaHoy,
            plant.Notes ?? "",
            cantidad,
            plant.Environment,
            plant.PotType,
            []);
    }
}

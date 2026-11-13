using System.Text.Json;
using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Plants.Commands;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantLifecycleService : IPlantLifecycleService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IPlantReadRepository _plantReadRepository;
    private readonly ISpeciesRepository _speciesRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly ILocationAreaRepository _locationAreaRepository;
    private readonly IPlantPhotoRepository _plantPhotoRepository;
    private readonly IPlantPhotoStorage _plantPhotoStorage;
    private readonly IDevicePlantAssignmentRepository _devicePlantAssignmentRepository;
    private readonly IPlantTaskRepository _plantTaskRepository;
    private readonly IAiRunRepository _aiRunRepository;
    private readonly IUnitOfWork _unitOfWork;

    public PlantLifecycleService(
        IPlantRepository plantRepository,
        IPlantReadRepository plantReadRepository,
        ISpeciesRepository speciesRepository,
        ILocationRepository locationRepository,
        ILocationAreaRepository locationAreaRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IDevicePlantAssignmentRepository devicePlantAssignmentRepository,
        IPlantTaskRepository plantTaskRepository,
        IAiRunRepository aiRunRepository,
        IUnitOfWork unitOfWork)
    {
        _plantRepository = plantRepository;
        _plantReadRepository = plantReadRepository;
        _speciesRepository = speciesRepository;
        _locationRepository = locationRepository;
        _locationAreaRepository = locationAreaRepository;
        _plantPhotoRepository = plantPhotoRepository;
        _plantPhotoStorage = plantPhotoStorage;
        _devicePlantAssignmentRepository = devicePlantAssignmentRepository;
        _plantTaskRepository = plantTaskRepository;
        _aiRunRepository = aiRunRepository;
        _unitOfWork = unitOfWork;
    }

    public async Task<PlantDetailDto> CreatePlantAsync(
        CreatePlantCommand command,
        CancellationToken cancellationToken = default)
    {
        var scientificName = string.IsNullOrWhiteSpace(command.ScientificName)
            ? null
            : command.ScientificName.Trim();
        var species = scientificName is null
            ? null
            : await _speciesRepository.GetByScientificNameAsync(scientificName, cancellationToken);

        if (species is null)
        {
            var careSheet = command.IdentificationResult?.FichaPlanta;
            species = new Species
            {
                ScientificName = scientificName,
                CommonName = command.CommonName.Trim(),
                Category = command.Category?.Trim(),
                BaseWateringIntervalHours = PlantSetupHelper.NormalizeWateringInterval(careSheet?.IntervaloRiegoBaseHoras),
                WateringDemand = PlantSetupHelper.NormalizeWateringDemand(careSheet?.DemandaAgua),
                WateringCriterion = string.IsNullOrWhiteSpace(careSheet?.CriterioRiego)
                    ? null
                    : careSheet.CriterioRiego.Trim(),
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _speciesRepository.AddAsync(species, cancellationToken);
        }

        var location = await PlantSetupHelper.ValidateLocationAndAreaAsync(
            _locationRepository,
            _locationAreaRepository,
            command.LocationId,
            command.LocationAreaId,
            command.OwnerUserId,
            cancellationToken);

        var plant = new Plant
        {
            OwnerUserId = command.OwnerUserId,
            SpeciesId = species?.Id,
            LocationId = location.Id,
            LocationAreaId = command.LocationAreaId,
            Name = command.Name.Trim(),
            LifecycleStage = command.LifecycleStage,
            Environment = command.Environment,
            PotType = command.PotType,
            PotVolumeLiters = command.PotVolumeLiters,
            AcquiredAt = command.AcquiredAt,
            Notes = command.Notes?.Trim(),
            UpdatedAt = DateTimeOffset.UtcNow,
        };
        var wateringFrequency = WateringFrequencyCalculator.Calculate(species, plant);
        plant.CalculatedWateringIntervalHours = wateringFrequency.IntervalHours;
        plant.WateringSource = wateringFrequency.Source;

        string? storageKey = null;
        try
        {
            if (command.Photo is not null && command.PhotoContentType is not null)
            {
                storageKey = await _plantPhotoStorage.SaveAsync(
                    command.Photo,
                    command.PhotoContentType,
                    cancellationToken);
                await _plantPhotoRepository.AddAsync(new PlantPhoto
                {
                    PlantId = plant.Id,
                    StorageKey = storageKey,
                    Kind = "profile",
                    AltText = command.CommonName.Trim(),
                    HealthStatus = "healthy",
                    HealthSummary = "Estado inicial al registrar la planta."
                }, cancellationToken);
            }

            await _plantRepository.AddAsync(plant, cancellationToken);
            if (command.IdentificationResult is { } identificationResult)
            {
                var completedAt = DateTimeOffset.UtcNow;
                await _aiRunRepository.AddAsync(new AiRun
                {
                    PlantId = plant.Id,
                    Purpose = "species_identification",
                    Provider = "BotanIA",
                    Model = "plant-identification-workflow",
                    Status = "completed",
                    ValidatedResult = JsonSerializer.SerializeToDocument(identificationResult),
                    CompletedAt = completedAt
                }, cancellationToken);
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (storageKey is not null)
            {
                await _plantPhotoStorage.DeleteAsync(storageKey, CancellationToken.None);
            }

            throw;
        }

        return await _plantReadRepository.GetDetailByIdAsync(
                plant.Id,
                command.OwnerUserId,
                cancellationToken)
            ?? throw new InvalidOperationException("La planta guardada no pudo recuperarse.");
    }

    public async Task<ArchivePlantResult> ArchivePlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.OwnerUserId != userId)
        {
            return ArchivePlantResult.NotFound;
        }

        if (plant.ArchivedAt is not null)
        {
            return ArchivePlantResult.AlreadyArchived;
        }

        plant.Archive();

        var activeAssignments = await _devicePlantAssignmentRepository.GetActiveByPlantIdAsync(plantId, cancellationToken);
        foreach (var assignment in activeAssignments)
        {
            assignment.UnassignedAt = DateTimeOffset.UtcNow;
        }

        var pendingTasks = await _plantTaskRepository.GetPendingByPlantIdAsync(plantId, cancellationToken);
        foreach (var task in pendingTasks)
        {
            task.Status = "cancelled";
            task.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ArchivePlantResult.Success;
    }

    public async Task<UnarchivePlantResult> UnarchivePlantAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.OwnerUserId != userId)
        {
            return UnarchivePlantResult.NotFound;
        }

        if (plant.ArchivedAt is null)
        {
            return UnarchivePlantResult.NotArchived;
        }

        plant.Unarchive();

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return UnarchivePlantResult.Success;
    }
}

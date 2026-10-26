using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using System.Globalization;
using System.Text.Json;

namespace BotanIA.Application.Plants;

public sealed class PlantService : IPlantService
{
    private readonly IPlantRepository _plantRepository;
    private readonly ISpeciesRepository _speciesRepository;
    private readonly ILocationRepository _locationRepository;
    private readonly IPlantPhotoRepository _plantPhotoRepository;
    private readonly IPlantPhotoStorage _plantPhotoStorage;
    private readonly IAiRunRepository _aiRunRepository;
    private readonly IHealthAssessmentRepository _healthAssessmentRepository;
    private readonly IPlantImageAnalyzer _plantImageAnalyzer;
    private readonly IDevicePlantAssignmentRepository _devicePlantAssignmentRepository;
    private readonly IPlantTaskRepository _plantTaskRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICareEventRepository _careEventRepository;
    private readonly INotificationRepository _notificationRepository;

    public PlantService(
        IPlantRepository plantRepository,
        ISpeciesRepository speciesRepository,
        ILocationRepository locationRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IDevicePlantAssignmentRepository devicePlantAssignmentRepository,
        IPlantTaskRepository plantTaskRepository,
        IAiRunRepository aiRunRepository,
        IHealthAssessmentRepository healthAssessmentRepository,
        IPlantImageAnalyzer plantImageAnalyzer,
        IUnitOfWork unitOfWork,
        ICareEventRepository careEventRepository,
        INotificationRepository notificationRepository)
    {
        _plantRepository = plantRepository;
        _speciesRepository = speciesRepository;
        _locationRepository = locationRepository;
        _plantPhotoRepository = plantPhotoRepository;
        _plantPhotoStorage = plantPhotoStorage;
        _devicePlantAssignmentRepository = devicePlantAssignmentRepository;
        _plantTaskRepository = plantTaskRepository;
        _aiRunRepository = aiRunRepository;
        _healthAssessmentRepository = healthAssessmentRepository;
        _plantImageAnalyzer = plantImageAnalyzer;
        _unitOfWork = unitOfWork;
        _careEventRepository = careEventRepository;
        _notificationRepository = notificationRepository;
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

    public async Task<PlantComparisonDiagnosisDto?> DiagnoseByPhotoComparisonAsync(
        Guid plantId,
        Guid userId,
        Stream currentPhoto,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var referencePhoto = await _plantPhotoRepository.GetComparisonReferencePhotoAsync(plantId, cancellationToken);
        if (referencePhoto is null || referencePhoto.ArchivedAt is not null)
        {
            throw new InvalidOperationException("La planta no tiene una foto activa guardada para comparar.");
        }

        await using var originalStream = await _plantPhotoStorage.OpenReadAsync(
            referencePhoto.StorageKey,
            cancellationToken);
        using var originalImage = new MemoryStream();
        await originalStream.CopyToAsync(originalImage, cancellationToken);
        originalImage.Position = 0;
        using var currentImage = new MemoryStream();
        await currentPhoto.CopyToAsync(currentImage, cancellationToken);
        currentImage.Position = 0;

        var result = ImagesAreIdentical(originalImage, currentImage)
            ? new PlantComparisonDiagnosisDto(
                "unknown",
                1m,
                "Las fotos son idénticas; no hay cambios visuales que comparar.",
                [],
                [],
                ["Tomá una foto nueva desde otro ángulo o con cambios visibles para evaluar la evolución."],
                DateTimeOffset.UtcNow,
                string.Empty,
                string.Empty,
                DateTimeOffset.MinValue,
                string.Empty)
            : await AnalyzePhotoComparisonAsync(
                plant,
                referencePhoto,
                originalImage,
                currentImage,
                contentType,
                cancellationToken);

        var assessedAt = DateTimeOffset.UtcNow;
        var assessedResult = result with
        {
            AssessedAt = assessedAt,
            ReferencePhotoStorageKey = referencePhoto.StorageKey,
            ReferencePhotoKind = referencePhoto.Kind,
            ReferencePhotoCapturedAt = referencePhoto.CapturedAt ?? referencePhoto.CreatedAt
        };

        string? storedPhotoKey = null;
        try
        {
            currentImage.Position = 0;
            storedPhotoKey = await _plantPhotoStorage.SaveAsync(
                currentImage,
                contentType,
                cancellationToken);
            assessedResult = assessedResult with { CurrentPhotoStorageKey = storedPhotoKey };
            var aiRun = new AiRun
            {
                PlantId = plant.Id,
                Purpose = "follow_up",
                Provider = "LM Studio",
                Model = "LM Studio vision model",
                Status = "completed",
                Confidence = result.Confidence,
                ValidatedResult = JsonSerializer.SerializeToDocument(assessedResult),
                CompletedAt = assessedAt
            };
            var healthAssessment = new HealthAssessment
            {
                PlantId = plant.Id,
                AiRunId = aiRun.Id,
                HealthStatus = result.HealthStatus,
                Summary = result.Summary,
                Source = "ai",
                Confidence = result.Confidence,
                AssessedAt = assessedAt
            };
            await _plantPhotoRepository.AddAsync(new PlantPhoto
            {
                PlantId = plant.Id,
                StorageKey = storedPhotoKey,
                Kind = "diagnosis",
                AltText = $"Foto para seguimiento de {plant.Name}",
                CapturedAt = assessedAt,
                CreatedAt = assessedAt,
                HealthStatus = result.HealthStatus,
                HealthSummary = result.Summary
            }, cancellationToken);
            await _aiRunRepository.AddAsync(aiRun, cancellationToken);
            await _healthAssessmentRepository.AddAsync(healthAssessment, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (storedPhotoKey is not null)
            {
                await _plantPhotoStorage.DeleteAsync(storedPhotoKey, CancellationToken.None);
            }

            throw;
        }

        return assessedResult;
    }

    public async Task<bool> ArchivePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var photo = await GetOwnedPlantPhotoAsync(plantId, photoId, userId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        photo.ArchivedAt ??= DateTimeOffset.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> DeletePhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var photo = await GetOwnedPlantPhotoAsync(plantId, photoId, userId, cancellationToken);
        if (photo is null)
        {
            return false;
        }

        await _plantPhotoStorage.DeleteAsync(photo.StorageKey, cancellationToken);
        await _plantPhotoRepository.RemoveWithRelatedDiagnosisAsync(photo, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<PlantPhoto?> GetOwnedPlantPhotoAsync(
        Guid plantId,
        Guid photoId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var photo = await _plantPhotoRepository.GetByIdAsync(photoId, cancellationToken);
        return photo?.PlantId == plantId ? photo : null;
    }

    private static string GetImageContentType(string storageKey) =>
        Path.GetExtension(storageKey).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => throw new InvalidOperationException("El formato de la foto original no es compatible para el diagnóstico.")
        };

    private async Task<PlantComparisonDiagnosisDto> AnalyzePhotoComparisonAsync(
        Plant plant,
        PlantPhoto referencePhoto,
        Stream originalImage,
        Stream currentImage,
        string currentContentType,
        CancellationToken cancellationToken)
    {
        var scientificName = plant.SpeciesId is { } speciesId
            ? await _speciesRepository.GetByIdAsync(speciesId, cancellationToken)
            : null;
        originalImage.Position = 0;
        currentImage.Position = 0;
        return await _plantImageAnalyzer.ComparePlantPhotosAsync(
            originalImage,
            GetImageContentType(referencePhoto.StorageKey),
            currentImage,
            currentContentType,
            plant.Name,
            scientificName?.ScientificName ?? string.Empty,
            cancellationToken);
    }

    private static bool ImagesAreIdentical(MemoryStream first, MemoryStream second) =>
        first.Length == second.Length
        && first.GetBuffer().AsSpan(0, checked((int)first.Length))
            .SequenceEqual(second.GetBuffer().AsSpan(0, checked((int)second.Length)));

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
            throw new InvalidOperationException("La planta no está en estado 'seedling'.");
        }

        // Verificación de antigüedad mínima (si se dispone de AcquiredAt)
        const int MinDaysForTransplant = 14; // ajustar según requisitos
        if (plant.AcquiredAt.HasValue)
        {
            var acquired = plant.AcquiredAt.Value;
            var now = DateOnly.FromDateTime(DateTime.UtcNow);
            var days = (now.ToDateTime(TimeOnly.MinValue) - acquired.ToDateTime(TimeOnly.MinValue)).TotalDays;
            if (days < MinDaysForTransplant)
            {
                throw new InvalidOperationException($"La planta debe tener al menos {MinDaysForTransplant} días desde la siembra para trasplantar.");
            }
        }

        // TODO: Verificar los tres hitos (si dispones de la información) -> comprobar en eventos, tareas o mediciones
        // if (!CheckMilestones(plantId)) { throw new InvalidOperationException("No se han alcanzado los hitos necesarios para el trasplante."); }

        plant.LifecycleStage = "mature";
        plant.UpdatedAt = DateTimeOffset.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetSummariesByUserIdAsync(userId, cancellationToken);
    }

    public Task<PlantDetailDto?> GetPlantDetailAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetDetailByIdAsync(plantId, userId, cancellationToken);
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
            species = new Species
            {
                ScientificName = scientificName,
                CommonName = command.CommonName.Trim(),
                Category = command.Category?.Trim(),
                UpdatedAt = DateTimeOffset.UtcNow
            };
            await _speciesRepository.AddAsync(species, cancellationToken);
        }

        var location = await _locationRepository.GetByIdAndOwnerAsync(
            command.LocationId,
            command.OwnerUserId,
            cancellationToken);
        if (location is null)
        {
            throw new InvalidOperationException("El domicilio seleccionado no existe o no pertenece al usuario.");
        }

        var plant = new Plant
        {
            OwnerUserId = command.OwnerUserId,
            SpeciesId = species?.Id,
            LocationId = location.Id,
            Name = command.Name.Trim(),
            LifecycleStage = command.LifecycleStage,
            Environment = command.Environment,
            PotType = command.PotType,
            PotVolumeLiters = command.PotVolumeLiters,
            AcquiredAt = command.AcquiredAt,
            Notes = command.Notes?.Trim(),
            UpdatedAt = DateTimeOffset.UtcNow,
        };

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

        return await _plantRepository.GetDetailByIdAsync(
                plant.Id,
                command.OwnerUserId,
                cancellationToken)
            ?? throw new InvalidOperationException("La planta guardada no pudo recuperarse.");
    }

    public Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogAsync(
        Guid userId,
        CancellationToken cancellationToken = default,
        Guid? locationId = null)
    {
        return _plantRepository.GetCatalogByUserIdAsync(userId, cancellationToken, locationId);
    }

    public async Task<object?> GetSheetByIdAsync(
       Guid plantId,
       Guid userId,
       CancellationToken cancellationToken = default)
    {
        var stage = await _plantRepository.GetLifecycleStageAsync(plantId, userId, cancellationToken);
        if (stage is null)
        {
            return null;
        }
        if (string.Equals(stage, "seed", StringComparison.OrdinalIgnoreCase))
        {
            return await _plantRepository.GetSeedSheetByIdAsync(plantId, userId, cancellationToken);
        }else if(string.Equals(stage, "seedling", StringComparison.OrdinalIgnoreCase))
        {
            return await _plantRepository.GetSeedlingSheetByIdAsync(plantId, userId, cancellationToken);
        }
        return await _plantRepository.GetPlantSheetByIdAsync(plantId, userId, cancellationToken);
    }

    public Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetPlantSheetByIdAsync(plantId, userId, cancellationToken);
    }

    public Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetSeedSheetByIdAsync(plantId, userId, cancellationToken);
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

        return await _plantRepository.GetCatalogItemByIdAsync(seedId, userId, cancellationToken);
    }

    public async Task<SeedSheetDataDto> CreateSeedAsync(
        CreateSeedCommand command,
        CancellationToken cancellationToken = default)
    {
        var location = await _locationRepository.GetByIdAndOwnerAsync(
            command.LocationId,
            command.OwnerUserId,
            cancellationToken);
        if (location is null)
        {
            throw new InvalidOperationException("El domicilio seleccionado no existe o no pertenece al usuario.");
        }

        var scientificName = NormalizeUnidentified(command.ScientificName);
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
            Name = command.CommonName.Trim(),
            LifecycleStage = "seed",
            Environment = command.Environment,
            PotType = string.IsNullOrWhiteSpace(command.PotType) ? null : command.PotType.Trim(),
            AcquiredAt = command.AcquiredAt ?? DateOnly.FromDateTime(DateTime.UtcNow),
            Notes = string.IsNullOrWhiteSpace(command.Notes) ? null : command.Notes.Trim(),
            UpdatedAt = DateTimeOffset.UtcNow
            // pendiente de update bd: command.Quantity -> plant.seed_quantity
        };

        await _plantRepository.AddAsync(plant, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ToSeedSheet(
            plant,
            species.ScientificName,
            location.Name,
            command.Quantity,
            regadaHoy: false);
    }
    public async Task<bool> ConfirmSeedWateringAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default)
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
        // 1. Buscamos la entidad usando el repositorio (que internamente hace el filtrado y Tracking)
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);

        // Validamos que exista, no esté archivada y le pertenezca al usuario
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        // 2. Guardamos la imagen en el Storage (que actualmente puede estar simulado)
        // Cuando implementen Cloudinary, solo tocarán la clase que implementa IPlantPhotoStorage.
        var storageKey = await _plantPhotoStorage.SaveAsync(imageStream, contentType, cancellationToken);

        // 3. Creamos el registro de la foto usando el repositorio de fotos
        var photoRecord = new PlantPhoto
        {
            PlantId = plant.Id,
            StorageKey = storageKey,
            Kind = "profile", // Lo marcamos como perfil para que sea la principal
            AltText = plant.Name,
            CreatedAt = DateTimeOffset.UtcNow,
            CapturedAt = DateTimeOffset.UtcNow
        };

        await _plantPhotoRepository.AddAsync(photoRecord, cancellationToken);

        // Impactamos los cambios en PostgreSQL a través del Unit of Work
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // 4. Retornamos la ficha actualizada
        return await _plantRepository.GetSeedlingSheetByIdAsync(plantId, userId, cancellationToken);
    }

    private static string? NormalizeUnidentified(string? scientificName)
    {
        var value = scientificName?.Trim();
        if (string.IsNullOrWhiteSpace(value) ||
            value.Equals("Sin identificar", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return value;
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
    public Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            throw new InvalidOperationException("El inicio del período no puede ser posterior al final.");
        }
        if (from.HasValue && to.HasValue && to.Value - from.Value > TimeSpan.FromDays(31))
        {
            throw new InvalidOperationException("El período consultado no puede superar los 31 días.");
        }
        return _plantRepository.GetTasksByUserIdAsync(userId, from, to, cancellationToken);
    }

    public async Task<PlantTaskDto?> CreateTaskAsync(
        Guid plantId,
        Guid userId,
        CreatePlantTaskCommand command,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }
        var actionType = command.ActionType.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(command.Title) || command.Title.Trim().Length > 200)
        {
            throw new InvalidOperationException("El título de la tarea debe tener entre 1 y 200 caracteres.");
        }
        if (actionType is not ("water" or "diagnosis"))
        {
            throw new InvalidOperationException("Solo se pueden registrar tareas de riego o diagnóstico.");
        }
        if (actionType == "diagnosis"
            && plant.LifecycleStage is "seed" or "seedling")
        {
            throw new InvalidOperationException("Las tareas de diagnóstico solo están disponibles para plantas.");
        }
        var task = new PlantTask
        {
            PlantId = plant.Id,
            ActionType = actionType,
            Title = command.Title.Trim(),
            Instructions = string.IsNullOrWhiteSpace(command.Instructions)
                ? null
                : command.Instructions.Trim(),
            DueAt = command.DueAt,
            Source = "user",
            Status = "pending",
            UpdatedAt = DateTimeOffset.UtcNow
        };
        await _plantTaskRepository.AddAsync(task, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToPlantTaskDto(task);
    }
    public async Task<PlantTaskDto?> CompleteDiagnosisTaskAsync(
        Guid plantId,
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }
        var task = await _plantTaskRepository.GetByIdAsync(taskId, cancellationToken);
        if (task is null || task.PlantId != plantId)
        {
            return null;
        }
        if (task.ActionType != "diagnosis" || task.Status != "pending")
        {
            throw new InvalidOperationException("Solo se pueden completar tareas de diagnóstico pendientes.");
        }
        if (plant.LifecycleStage is "seed" or "seedling")
        {
            throw new InvalidOperationException("Las tareas de diagnóstico solo están disponibles para plantas.");
        }
        var now = DateTimeOffset.UtcNow;
        task.Status = "completed";
        task.CompletedAt = now;
        task.UpdatedAt = now;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notificationRepository.ResolveTaskNotificationAsync(task.Id, now, cancellationToken);
        return ToPlantTaskDto(task);
    }
    public async Task<WateringResultDto?> RecordWateringAsync(
        Guid plantId,
        Guid userId,
        Guid? taskId,
        bool watered,
        decimal? amount,
        string? unit,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }
        var task = taskId.HasValue
            ? await _plantTaskRepository.GetByIdAsync(taskId.Value, cancellationToken)
            : await _plantTaskRepository.GetNextPendingAsync(plantId, "water", cancellationToken);
        if (taskId.HasValue && task is null)
        {
            throw new InvalidOperationException("La tarea de riego no existe.");
        }
        if (task is not null
            && (task.PlantId != plantId || task.ActionType != "water" || task.Status != "pending"))
        {
            throw new InvalidOperationException("La tarea de riego no existe o ya fue resuelta.");
        }
        if (!watered && task is null)
        {
            throw new InvalidOperationException("No hay una tarea de riego pendiente para omitir.");
        }
        var now = DateTimeOffset.UtcNow;
        if (watered)
        {
            if (amount.HasValue != !string.IsNullOrWhiteSpace(unit))
            {
                throw new InvalidOperationException("La cantidad y la unidad deben informarse juntas.");
            }
            var careEvent = new CareEvent
            {
                PlantId = plantId,
                PerformedByUserId = userId,
                CareType = "watering",
                Amount = amount,
                Unit = amount.HasValue ? unit!.Trim() : null,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
                Source = "manual",
                OccurredAt = now
            };
            await _careEventRepository.AddAsync(careEvent, cancellationToken);
            if (task is not null)
            {
                task.Status = "completed";
                task.CompletedAt = now;
                task.CompletedByCareEventId = careEvent.Id;
                task.UpdatedAt = now;
            }
        }
        else
        {
            task!.Status = "skipped";
            task.CompletedAt = now;
            task.UpdatedAt = now;
        }
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        if (task is not null)
        {
            await _notificationRepository.ResolveTaskNotificationAsync(task.Id, now, cancellationToken);
        }
        return new WateringResultDto(watered, task?.Id, task?.Status, now);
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
    public async Task<bool> RegisterTransplantAsync(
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
            throw new InvalidOperationException("Solo se puede registrar el trasplante de una seedling.");
        }
        if (!plant.CotyledonsUnfoldedAt.HasValue
            || !plant.TrueLeavesAppearedAt.HasValue
            || !plant.StemHardenedAt.HasValue)
        {
            throw new InvalidOperationException("Para registrar el trasplante, primero marcá los tres hitos de desarrollo.");
        }
        plant.TransplantedAt = DateTimeOffset.UtcNow;
        plant.LifecycleStage = "juvenile";
        plant.UpdatedAt = DateTimeOffset.UtcNow;
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }
    private static PlantTaskDto ToPlantTaskDto(PlantTask task) =>
        new(task.Id, task.PlantId, task.ActionType, task.Title, task.Instructions, task.Status, task.DueAt);
}

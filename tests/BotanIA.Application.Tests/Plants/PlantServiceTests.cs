using System.Text.Json;
using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class PlantServiceTests
{
    [Fact]
    public async Task queAlArchivarUnaFotoPropiaLaMarqueArchivadaYGuardeLosCambios()
    {
        var plantId = Guid.NewGuid();
        var photoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var photo = new PlantPhoto { Id = photoId, PlantId = plantId, StorageKey = "photo.png" };
        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Plant { Id = plantId, OwnerUserId = userId });
        var photoRepository = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepository
            .Setup(repository => repository.GetByIdAsync(photoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(photo);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new PlantPhotoService(
            plantRepository.Object,
            photoRepository.Object,
            Mock.Of<IPlantPhotoStorage>(),
            unitOfWork.Object);

        var result = await service.ArchivePhotoAsync(plantId, photoId, userId);

        Assert.True(result);
        Assert.NotNull(photo.ArchivedAt);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlEliminarUnaFotoBorreLaImagenAlmacenadaYLosRegistrosRelacionados()
    {
        var plantId = Guid.NewGuid();
        var photoId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var photo = new PlantPhoto { Id = photoId, PlantId = plantId, StorageKey = "photo.png" };
        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Plant { Id = plantId, OwnerUserId = userId });
        var photoRepository = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepository
            .Setup(repository => repository.GetByIdAsync(photoId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(photo);
        photoRepository
            .Setup(repository => repository.RemoveWithRelatedDiagnosisAsync(
                photo,
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorage
            .Setup(storage => storage.DeleteAsync("photo.png", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new PlantPhotoService(
            plantRepository.Object,
            photoRepository.Object,
            photoStorage.Object,
            unitOfWork.Object);

        var result = await service.DeletePhotoAsync(plantId, photoId, userId);

        Assert.True(result);
        photoStorage.Verify(storage => storage.DeleteAsync("photo.png", It.IsAny<CancellationToken>()), Times.Once);
        photoRepository.Verify(repository => repository.RemoveWithRelatedDiagnosisAsync(
            photo,
            It.IsAny<CancellationToken>()), Times.Once);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlArchivarUnaPlantaPropiaLaMarqueArchivadaYGuardeLosCambios()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant { Id = plantId, OwnerUserId = userId };
        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        var deviceAssignmentRepository = new Mock<IDevicePlantAssignmentRepository>(MockBehavior.Strict);
        deviceAssignmentRepository
            .Setup(repository => repository.GetActiveByPlantIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var plantTaskRepository = new Mock<IPlantTaskRepository>(MockBehavior.Strict);
        plantTaskRepository
            .Setup(repository => repository.GetPendingByPlantIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var service = new PlantLifecycleService(
            plantRepository.Object,
            Mock.Of<IPlantReadRepository>(),
            Mock.Of<ISpeciesRepository>(),
            Mock.Of<ILocationRepository>(),
            Mock.Of<ILocationAreaRepository>(),
            Mock.Of<IPlantPhotoRepository>(),
            Mock.Of<IPlantPhotoStorage>(),
            deviceAssignmentRepository.Object,
            plantTaskRepository.Object,
            Mock.Of<IAiRunRepository>(),
            unitOfWork.Object);

        var archived = await service.ArchivePlantAsync(plantId, userId);

        Assert.Equal(ArchivePlantResult.Success, archived);
        Assert.NotNull(plant.ArchivedAt);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlIntentarArchivarUnaPlantaAjenaNoLaArchive()
    {
        var plantId = Guid.NewGuid();
        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Plant { Id = plantId, OwnerUserId = Guid.NewGuid() });
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var service = new PlantLifecycleService(
            plantRepository.Object,
            Mock.Of<IPlantReadRepository>(),
            Mock.Of<ISpeciesRepository>(),
            Mock.Of<ILocationRepository>(),
            Mock.Of<ILocationAreaRepository>(),
            Mock.Of<IPlantPhotoRepository>(),
            Mock.Of<IPlantPhotoStorage>(),
            Mock.Of<IDevicePlantAssignmentRepository>(),
            Mock.Of<IPlantTaskRepository>(),
            Mock.Of<IAiRunRepository>(),
            unitOfWork.Object);

        var archived = await service.ArchivePlantAsync(plantId, Guid.NewGuid());

        Assert.Equal(ArchivePlantResult.NotFound, archived);
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlCompararLaMismaImagenInformeQueNoHayCambiosSinConsultarAlAnalizador()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Mi planta"
        };
        var referencePhoto = new PlantPhoto
        {
            PlantId = plantId,
            StorageKey = "original.png",
            Kind = "profile"
        };
        PlantPhoto? savedPhoto = null;
        HealthAssessment? savedAssessment = null;

        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var photoRepository = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepository
            .Setup(repository => repository.GetComparisonReferencePhotoAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(referencePhoto);
        photoRepository
            .Setup(repository => repository.AddAsync(It.IsAny<PlantPhoto>(), It.IsAny<CancellationToken>()))
            .Callback<PlantPhoto, CancellationToken>((photo, _) => savedPhoto = photo)
            .Returns(Task.CompletedTask);

        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorage
            .Setup(storage => storage.OpenReadAsync("original.png", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        photoStorage
            .Setup(storage => storage.SaveAsync(
                It.IsAny<Stream>(),
                "image/png",
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("diagnosis.png");
        photoStorage
            .Setup(storage => storage.DeleteAsync("diagnosis.png", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var assessmentRepository = new Mock<IHealthAssessmentRepository>(MockBehavior.Strict);
        assessmentRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<HealthAssessment>(),
                It.IsAny<CancellationToken>()))
            .Callback<HealthAssessment, CancellationToken>((assessment, _) => savedAssessment = assessment)
            .Returns(Task.CompletedTask);
        var aiRunRepository = new Mock<IAiRunRepository>(MockBehavior.Strict);
        aiRunRepository
            .Setup(repository => repository.AddAsync(It.IsAny<AiRun>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        var analyzer = new Mock<IPlantImageAnalyzer>(MockBehavior.Strict);

        var service = new PlantDiagnosisService(
            plantRepository.Object,
            Mock.Of<ISpeciesRepository>(),
            photoRepository.Object,
            photoStorage.Object,
            aiRunRepository.Object,
            assessmentRepository.Object,
            analyzer.Object,
            unitOfWork.Object);

        using var currentPhoto = new MemoryStream([1, 2, 3]);
        var result = await service.DiagnoseByPhotoComparisonAsync(
            plantId,
            userId,
            currentPhoto,
            "image/png");

        Assert.NotNull(result);
        Assert.Equal("unknown", result.HealthStatus);
        Assert.Equal(1m, result.Confidence);
        Assert.Contains("idénticas", result.Summary);
        Assert.Empty(result.VisibleChanges);
        Assert.NotNull(savedPhoto);
        Assert.Equal("diagnosis.png", savedPhoto.StorageKey);
        Assert.NotNull(savedAssessment);
        Assert.Equal("unknown", savedAssessment.HealthStatus);
        analyzer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlCompararFotosConUnaReferenciaArchivadaRechaceElDiagnostico()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Mi planta"
        };
        var archivedPhoto = new PlantPhoto
        {
            PlantId = plantId,
            StorageKey = "archived.jpg",
            Kind = "diagnosis",
            ArchivedAt = DateTimeOffset.UtcNow
        };

        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        var photoRepository = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepository
            .Setup(repository => repository.GetComparisonReferencePhotoAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(archivedPhoto);
        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        var analyzer = new Mock<IPlantImageAnalyzer>(MockBehavior.Strict);

        var service = new PlantDiagnosisService(
            plantRepository.Object,
            Mock.Of<ISpeciesRepository>(),
            photoRepository.Object,
            photoStorage.Object,
            Mock.Of<IAiRunRepository>(),
            Mock.Of<IHealthAssessmentRepository>(),
            analyzer.Object,
            Mock.Of<IUnitOfWork>());

        using var currentPhoto = new MemoryStream([4, 5, 6]);
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.DiagnoseByPhotoComparisonAsync(
                plantId,
                userId,
                currentPhoto,
                "image/jpeg"));

        Assert.Contains("foto activa", exception.Message);
        photoStorage.VerifyNoOtherCalls();
        analyzer.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlCompararFotosAnaliceYGuardeLaFotoDeSeguimientoYLaEvaluacion()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var speciesId = Guid.NewGuid();
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            SpeciesId = speciesId,
            Name = "Mi planta"
        };
        var originalPhoto = new PlantPhoto
        {
            PlantId = plantId,
            StorageKey = "original.jpg",
            Kind = "profile"
        };
        var result = new PlantComparisonDiagnosisDto(
            "mild_stress",
            0.82m,
            "Se observan hojas amarillas.",
            ["Aparecieron hojas amarillas."],
            ["Revisar posibles manchas."],
            ["Inspeccionar el envés de las hojas."],
            DateTimeOffset.UtcNow,
            string.Empty,
            string.Empty,
            DateTimeOffset.MinValue,
            string.Empty);
        byte[]? analyzedOriginal = null;
        byte[]? analyzedCurrent = null;
        byte[]? storedCurrent = null;
        PlantPhoto? savedPhoto = null;
        AiRun? savedAiRun = null;
        HealthAssessment? savedAssessment = null;

        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var speciesRepository = new Mock<ISpeciesRepository>(MockBehavior.Strict);
        speciesRepository
            .Setup(repository => repository.GetByIdAsync(speciesId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Species { Id = speciesId, ScientificName = "Planta scientifica" });

        var photoRepository = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepository
            .Setup(repository => repository.GetComparisonReferencePhotoAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(originalPhoto);
        photoRepository
            .Setup(repository => repository.AddAsync(It.IsAny<PlantPhoto>(), It.IsAny<CancellationToken>()))
            .Callback<PlantPhoto, CancellationToken>((photo, _) => savedPhoto = photo)
            .Returns(Task.CompletedTask);

        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorage
            .Setup(storage => storage.OpenReadAsync("original.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        photoStorage
            .Setup(storage => storage.SaveAsync(
                It.IsAny<Stream>(),
                "image/png",
                It.IsAny<CancellationToken>()))
            .Callback<Stream, string, CancellationToken>((stream, _, _) =>
            {
                using var copy = new MemoryStream();
                stream.CopyTo(copy);
                storedCurrent = copy.ToArray();
            })
            .ReturnsAsync("diagnosis.png");
        photoStorage
            .Setup(storage => storage.DeleteAsync("diagnosis.png", It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var imageAnalyzer = new Mock<IPlantImageAnalyzer>(MockBehavior.Strict);
        imageAnalyzer
            .Setup(analyzer => analyzer.ComparePlantPhotosAsync(
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<Stream>(),
                "image/png",
                "Mi planta",
                "Planta scientifica",
                It.IsAny<CancellationToken>()))
            .Callback<Stream, string, Stream, string, string, string, CancellationToken>(
                (original, _, current, _, _, _, _) =>
                {
                    using var originalCopy = new MemoryStream();
                    using var currentCopy = new MemoryStream();
                    original.CopyTo(originalCopy);
                    current.CopyTo(currentCopy);
                    analyzedOriginal = originalCopy.ToArray();
                    analyzedCurrent = currentCopy.ToArray();
                })
            .ReturnsAsync(result);

        var aiRunRepository = new Mock<IAiRunRepository>(MockBehavior.Strict);
        aiRunRepository
            .Setup(repository => repository.AddAsync(It.IsAny<AiRun>(), It.IsAny<CancellationToken>()))
            .Callback<AiRun, CancellationToken>((run, _) => savedAiRun = run)
            .Returns(Task.CompletedTask);
        var assessmentRepository = new Mock<IHealthAssessmentRepository>(MockBehavior.Strict);
        assessmentRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<HealthAssessment>(),
                It.IsAny<CancellationToken>()))
            .Callback<HealthAssessment, CancellationToken>((assessment, _) => savedAssessment = assessment)
            .Returns(Task.CompletedTask);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new PlantDiagnosisService(
            plantRepository.Object,
            speciesRepository.Object,
            photoRepository.Object,
            photoStorage.Object,
            aiRunRepository.Object,
            assessmentRepository.Object,
            imageAnalyzer.Object,
            unitOfWork.Object);

        using var currentPhoto = new MemoryStream([4, 5, 6]);
        var diagnosis = await service.DiagnoseByPhotoComparisonAsync(
            plantId,
            userId,
            currentPhoto,
            "image/png");

        Assert.Equal(result.HealthStatus, diagnosis?.HealthStatus);
        Assert.Equal([1, 2, 3], analyzedOriginal);
        Assert.Equal([4, 5, 6], analyzedCurrent);
        Assert.Equal([4, 5, 6], storedCurrent);
        Assert.NotNull(savedPhoto);
        Assert.Equal("diagnosis.png", savedPhoto.StorageKey);
        Assert.Equal("diagnosis", savedPhoto.Kind);
        Assert.Equal(diagnosis?.AssessedAt, savedPhoto.CapturedAt);
        Assert.Equal(originalPhoto.StorageKey, diagnosis?.ReferencePhotoStorageKey);
        Assert.Equal(originalPhoto.Kind, diagnosis?.ReferencePhotoKind);
        Assert.Equal(originalPhoto.CreatedAt, diagnosis?.ReferencePhotoCapturedAt);
        Assert.Equal("diagnosis.png", diagnosis?.CurrentPhotoStorageKey);
        Assert.NotNull(savedAiRun);
        Assert.Equal("follow_up", savedAiRun.Purpose);
        Assert.Equal(savedAiRun.Id, diagnosis?.EvaluationId);
        Assert.Equal(
            savedAiRun.Id.ToString(),
            savedAiRun.ValidatedResult?.RootElement.GetProperty("EvaluationId").GetString());
        Assert.Equal(
            "diagnosis.png",
            savedAiRun.ValidatedResult?.RootElement.GetProperty("CurrentPhotoStorageKey").GetString());
        Assert.Equal(
            "original.jpg",
            savedAiRun.ValidatedResult?.RootElement.GetProperty("ReferencePhotoStorageKey").GetString());
        Assert.NotNull(savedAssessment);
        Assert.Equal(savedAiRun.Id, savedAssessment.AiRunId);
        Assert.Equal(result.HealthStatus, savedAssessment.HealthStatus);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlDiagnosticarConContextBuilderGuardeSnapshotYExpongaMetadataContextual()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            Name = "Albahaca"
        };
        var originalPhoto = new PlantPhoto
        {
            PlantId = plantId,
            StorageKey = "original.jpg",
            Kind = "profile",
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-5)
        };
        var contextUsed = new EvaluationContextUsedDto(
            true,
            "v1",
            "follow-up-contextual-v1",
            30,
            2,
            1,
            1,
            1,
            0,
            false,
            true,
            [Guid.NewGuid(), Guid.NewGuid()],
            [Guid.NewGuid()],
            [Guid.NewGuid()],
            [Guid.NewGuid()],
            []);
        var builtContext = new PlantEvaluationContextDto(
            "v1",
            "follow-up-contextual-v1",
            DateTimeOffset.UtcNow,
            plantId,
            locationId,
            null,
            null,
            "Albahaca",
            null,
            null,
            true,
            "mature",
            "outdoor",
            null,
            null,
            originalPhoto.CreatedAt,
            "created_at",
            DateTimeOffset.UtcNow,
            [],
            [],
            [],
            null,
            null,
            """{"plant":{"name":"Albahaca"}}""",
            "hash-sha256",
            contextUsed);
        var analyzerResult = new PlantComparisonDiagnosisDto(
            "recovering",
            0.88m,
            "Brotes nuevos.",
            ["Más hojas."],
            [],
            ["Seguir observando."],
            DateTimeOffset.UtcNow,
            string.Empty,
            string.Empty,
            DateTimeOffset.MinValue,
            string.Empty,
            ContextualSummary: "Respondió bien a los cambios recientes.",
            ContextualRecommendations: ["Mantener exposición actual."],
            ContextUsed: contextUsed);
        AiRun? savedAiRun = null;

        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>())).ReturnsAsync(plant);
        var speciesRepository = new Mock<ISpeciesRepository>(MockBehavior.Strict);
        var photoRepository = new Mock<IPlantPhotoRepository>(MockBehavior.Strict);
        photoRepository.Setup(r => r.GetComparisonReferencePhotoAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(originalPhoto);
        photoRepository.Setup(r => r.AddAsync(It.IsAny<PlantPhoto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        photoStorage.Setup(s => s.OpenReadAsync("original.jpg", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream([1, 2, 3]));
        photoStorage.Setup(s => s.SaveAsync(It.IsAny<Stream>(), "image/jpeg", It.IsAny<CancellationToken>()))
            .ReturnsAsync("current.jpg");
        var aiRunRepository = new Mock<IAiRunRepository>(MockBehavior.Strict);
        aiRunRepository.Setup(r => r.AddAsync(It.IsAny<AiRun>(), It.IsAny<CancellationToken>()))
            .Callback<AiRun, CancellationToken>((run, _) => savedAiRun = run)
            .Returns(Task.CompletedTask);
        var assessmentRepository = new Mock<IHealthAssessmentRepository>(MockBehavior.Strict);
        assessmentRepository.Setup(r => r.AddAsync(It.IsAny<HealthAssessment>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var contextBuilder = new Mock<IPlantEvaluationContextBuilder>(MockBehavior.Strict);
        contextBuilder.Setup(b => b.BuildAsync(
                plant,
                null,
                originalPhoto,
                It.IsAny<DateTimeOffset>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(builtContext);
        var imageAnalyzer = new Mock<IPlantImageAnalyzer>(MockBehavior.Strict);
        imageAnalyzer.Setup(a => a.ComparePlantPhotosAsync(
                It.IsAny<Stream>(),
                "image/jpeg",
                It.IsAny<Stream>(),
                "image/jpeg",
                "Albahaca",
                string.Empty,
                builtContext,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(analyzerResult);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = new PlantDiagnosisService(
            plantRepository.Object,
            speciesRepository.Object,
            photoRepository.Object,
            photoStorage.Object,
            aiRunRepository.Object,
            assessmentRepository.Object,
            imageAnalyzer.Object,
            unitOfWork.Object,
            contextBuilder.Object);

        using var currentPhoto = new MemoryStream([4, 5, 6]);
        var diagnosis = await service.DiagnoseByPhotoComparisonAsync(plantId, userId, currentPhoto, "image/jpeg");

        Assert.NotNull(diagnosis);
        Assert.NotNull(savedAiRun);
        Assert.Equal(locationId, savedAiRun!.LocationId);
        Assert.Equal("hash-sha256", savedAiRun.ContextHash);
        Assert.Equal("follow-up-contextual-v1", savedAiRun.PromptVersion);
        Assert.Equal("v1", savedAiRun.ContextVersion);
        Assert.NotNull(savedAiRun.ContextSnapshotJson);
        Assert.Equal(2, diagnosis!.ContextUsed?.CareEventsCount);
        Assert.Equal("Respondió bien a los cambios recientes.", diagnosis.ContextualSummary);
    }

    [Fact]
    public async Task queAlCrearUnaPlantaSinNombreCientificoGuardeLaIdentificacionYElNombreComun()
    {
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        Species? savedSpecies = null;
        Plant? savedPlant = null;
        AiRun? savedAiRun = null;
        var detail = new PlantDetailDto(
            plantId,
            userId,
            "Mi planta",
            "juvenile",
            "indoor",
            "Maceta",
            null,
            null,
            null,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            null,
            "Violeta",
            null,
            "Flores",
            null,
            null,
            null,
            null,
            []);

        var plantRepository = new Mock<IPlantRepository>(MockBehavior.Strict);
        plantRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<Plant>(),
                It.IsAny<CancellationToken>()))
            .Callback<Plant, CancellationToken>((plant, _) => savedPlant = plant)
            .Returns(Task.CompletedTask);
        var plantReadRepository = new Mock<IPlantReadRepository>(MockBehavior.Strict);
        plantReadRepository
            .Setup(repository => repository.GetDetailByIdAsync(
                It.IsAny<Guid>(),
                userId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(detail);

        var speciesRepository = new Mock<ISpeciesRepository>(MockBehavior.Strict);
        speciesRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<Species>(),
                It.IsAny<CancellationToken>()))
            .Callback<Species, CancellationToken>((species, _) => savedSpecies = species)
            .Returns(Task.CompletedTask);

        var aiRunRepository = new Mock<IAiRunRepository>(MockBehavior.Strict);
        aiRunRepository
            .Setup(repository => repository.AddAsync(
                It.IsAny<AiRun>(),
                It.IsAny<CancellationToken>()))
            .Callback<AiRun, CancellationToken>((run, _) => savedAiRun = run)
            .Returns(Task.CompletedTask);

        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork
            .Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var locationRepository = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepository
            .Setup(repository => repository.GetByIdAndOwnerAsync(
                locationId,
                userId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Location { Id = locationId, OwnerUserId = userId, Name = "Casa" });

        var service = new PlantLifecycleService(
            plantRepository.Object,
            plantReadRepository.Object,
            speciesRepository.Object,
            locationRepository.Object,
            Mock.Of<ILocationAreaRepository>(),
            Mock.Of<IPlantPhotoRepository>(),
            Mock.Of<IPlantPhotoStorage>(),
            Mock.Of<IDevicePlantAssignmentRepository>(),
            Mock.Of<IPlantTaskRepository>(),
            aiRunRepository.Object,
            unitOfWork.Object);

        var identification = new PlantIdentificationResult
        {
            Planta = "Violeta",
            Confianza = "alta",
            Advertencias = ["Revisar identificación"],
            Habito = "Herbácea",
            DiagnosticoVisual = "Flores visibles",
            FichaPlanta = new PlantCareSheet
            {
                NombreCientifico = null,
                TipoPlanta = "Flores",
                DemandaAgua = "media",
                LuzRecomendada = "Sol parcial",
                SustratoRecomendado = "Drenado",
                CriterioRiego = "Comprobar la humedad",
                IntervaloRiegoBaseHoras = 48
            }
        };

        await service.CreatePlantAsync(new CreatePlantCommand(
            userId,
            "Mi planta",
            "Violeta",
            null,
            "Flores",
            "juvenile",
            "indoor",
            "Maceta",
            null,
            null,
            null,
            locationId,
            null,
            null,
            null,
            null,
            identification));

        Assert.NotNull(savedPlant);
        Assert.NotNull(savedSpecies);
        Assert.Equal("Violeta", savedSpecies.CommonName);
        Assert.Null(savedSpecies.ScientificName);
        Assert.Equal(48, savedSpecies.BaseWateringIntervalHours);
        Assert.Equal("medium", savedSpecies.WateringDemand);
        Assert.Equal("Comprobar la humedad", savedSpecies.WateringCriterion);
        Assert.Equal(48, savedPlant.CalculatedWateringIntervalHours);
        Assert.Equal("catalog", savedPlant.WateringSource);
        Assert.Equal(savedSpecies.Id, savedPlant.SpeciesId);
        Assert.NotNull(savedAiRun);
        Assert.Equal(savedPlant.Id, savedAiRun.PlantId);
        Assert.Equal("species_identification", savedAiRun.Purpose);
        Assert.Equal("completed", savedAiRun.Status);
        Assert.NotNull(savedAiRun.ValidatedResult);
        Assert.Equal(
            "Revisar identificación",
            savedAiRun.ValidatedResult.RootElement
                .GetProperty("advertencias")[0]
                .GetString());
        Assert.Equal(
            "Sol parcial",
            savedAiRun.ValidatedResult.RootElement
                .GetProperty("fichaPlanta")
                .GetProperty("luzRecomendada")
                .GetString());
        Assert.Equal(
            "Violeta",
            JsonSerializer.Deserialize<PlantIdentificationResult>(savedAiRun.ValidatedResult.RootElement.GetRawText())?.Planta);
        unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}

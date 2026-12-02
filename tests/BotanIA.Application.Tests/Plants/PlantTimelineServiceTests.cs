using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Plants.Services;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantTimelineServiceTests
{
    [Fact]
    public async Task GetAsync_WhenPlantDoesNotBelongToUser_ReturnsNull()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        repository
            .Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Plant?)null);

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object);

        var result = await service.GetAsync(plantId, userId);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_WhenRegistrationMissing_CreatesInitialAssessmentAndMapsMilestones()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var profilePhotoId = Guid.NewGuid();
        var assessmentId = Guid.NewGuid();
        var createdAt = new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero);

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Jazmín",
            PotType = "Maceta",
            CreatedAt = createdAt
        };
        var profilePhoto = new PlantPhoto
        {
            Id = profilePhotoId,
            PlantId = plantId,
            Kind = "profile",
            StorageKey = "plants/jazmin.jpg",
            AltText = "Foto perfil",
            HealthStatus = "healthy",
            HealthSummary = "Alta saludable."
        };
        var assessment = new HealthAssessment
        {
            Id = assessmentId,
            PlantId = plantId,
            PhotoId = profilePhotoId,
            HealthStatus = "healthy",
            Summary = "Alta saludable.",
            Source = "human",
            ConditionLabel = "Registro inicial",
            TriggerCode = "registration",
            AssessedAt = createdAt
        };

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        repository.Setup(r => r.HasRegistrationAssessmentAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        repository.Setup(r => r.GetLatestActiveProfilePhotoAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(profilePhoto);
        repository.Setup(r => r.TryAddRegistrationAssessmentAsync(
                It.Is<HealthAssessment>(a =>
                    a.PlantId == plantId
                    && a.PhotoId == profilePhotoId
                    && a.TriggerCode == "registration"
                    && a.ConditionLabel == "Registro inicial"
                    && a.HealthStatus == "healthy"),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        repository.Setup(r => r.GetSourceDataAsync(plant, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelineSourceData(
                "Jasminum polyanthum",
                "Jazmín chino",
                "Casa",
                "Balcón",
                [profilePhoto],
                [assessment],
                [],
                [],
                [new PlantTimelineObservationRecord(Guid.NewGuid(), assessmentId, "Regada", createdAt, "Fede")]));

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object);

        var result = await service.GetAsync(plantId, userId);

        Assert.NotNull(result);
        Assert.Equal("Jazmín", result!.Plant.Name);
        Assert.Equal("Jasminum polyanthum", result.Plant.ScientificName);
        Assert.Equal("Balcón · En maceta", result.Plant.Location);
        Assert.Single(result.Milestones);
        Assert.Equal("Saludable (Registro inicial)", result.Milestones[0].Title);
        Assert.Null(result.Milestones[0].EvaluationId);
        Assert.Null(result.Milestones[0].Feedback);
        Assert.Single(result.Milestones[0].Observations);
        Assert.Equal("Fede", result.Milestones[0].Observations[0].Author);
        repository.VerifyAll();
    }

    [Fact]
    public async Task AddObservationAsync_WhenValid_SavesObservationAndFormatsAuthor()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var assessmentId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        repository.Setup(r => r.AssessmentExistsForOwnedPlantAsync(plantId, assessmentId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        repository.Setup(r => r.GetUserDisplayNameAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync("  Fede  ");
        repository.Setup(r => r.AddObservationAsync(
                It.Is<PlantObservation>(o =>
                    o.PlantId == plantId
                    && o.HealthAssessmentId == assessmentId
                    && o.AuthorUserId == userId
                    && o.Note == "Hojas firmes"),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object);

        var result = await service.AddObservationAsync(plantId, assessmentId, userId, "  Hojas firmes  ");

        Assert.NotNull(result);
        Assert.Equal("Fede", result!.Author);
        Assert.Equal("Hojas firmes", result.Text);
        repository.VerifyAll();
        unitOfWork.VerifyAll();
    }

    [Fact]
    public async Task GetAsync_WhenAiAssessmentHasFeedback_ExposesEvaluationIdAndFeedback()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var aiRunId = Guid.NewGuid();
        var assessmentId = Guid.NewGuid();
        var assessedAt = new DateTimeOffset(2026, 11, 16, 15, 0, 0, TimeSpan.Zero);

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LocationId = locationId,
            Name = "Tomate",
            CreatedAt = assessedAt.AddDays(-5)
        };
        var assessment = new HealthAssessment
        {
            Id = assessmentId,
            PlantId = plantId,
            AiRunId = aiRunId,
            HealthStatus = "mild_stress",
            Summary = "Hojas levemente caídas.",
            Source = "ai",
            TriggerCode = "photo_diagnosis",
            AssessedAt = assessedAt
        };
        var feedback = new EvaluationFeedback
        {
            Id = Guid.NewGuid(),
            EvaluationId = aiRunId,
            AuthorUserId = userId,
            LocationId = locationId,
            PlantId = plantId,
            Usefulness = "useful",
            ActionTaken = "some",
            Observation = "La moví a media sombra.",
            CreatedAt = assessedAt.AddHours(2),
            UpdatedAt = assessedAt.AddHours(3)
        };

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        repository.Setup(r => r.HasRegistrationAssessmentAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        repository.Setup(r => r.GetSourceDataAsync(plant, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelineSourceData(
                "Solanum lycopersicum",
                "Tomate",
                "Casa",
                "Patio",
                [],
                [assessment],
                [],
                [],
                [],
                [feedback]));

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object);
        var result = await service.GetAsync(plantId, userId);

        Assert.NotNull(result);
        Assert.Single(result!.Milestones);
        Assert.Equal(aiRunId, result.Milestones[0].EvaluationId);
        Assert.NotNull(result.Milestones[0].Feedback);
        Assert.Equal("useful", result.Milestones[0].Feedback!.Usefulness);
        Assert.Equal("some", result.Milestones[0].Feedback!.ActionTaken);
        Assert.Equal("La moví a media sombra.", result.Milestones[0].Feedback!.Observation);
        repository.VerifyAll();
    }

    [Fact]
    public async Task GetAsync_MergesCareEventsAndCompletedTasksWithoutDuplicatingLinkedTasks()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var baseTime = new DateTimeOffset(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Albahaca",
            CreatedAt = baseTime.AddDays(-3)
        };

        var assessment = new HealthAssessment
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            HealthStatus = "mild_stress",
            Summary = "Sustrato algo seco.",
            Source = "rule",
            ConditionLabel = "Humedad descendente",
            TriggerCode = "sensor",
            AssessedAt = baseTime
        };

        var careEvent = new CareEvent
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            PerformedByUserId = userId,
            CareType = "watering",
            Amount = 350m,
            Unit = "ml",
            Notes = "Sustrato húmedo parejo.",
            Source = "manual",
            OccurredAt = baseTime.AddHours(2)
        };

        var linkedWateringTask = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            CompletedByCareEventId = careEvent.Id,
            ActionType = "water",
            Title = "Regar albahaca",
            Instructions = "Aplicar agua sin mojar las hojas.",
            Source = "user",
            Status = "completed",
            CompletedAt = baseTime.AddHours(2)
        };

        var diagnosisTask = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            CompletedByCareEventId = null,
            ActionType = "diagnosis",
            Title = "Revisar envés de hojas",
            Instructions = "Controlar posibles manchas.",
            Source = "recommendation",
            Status = "completed",
            CompletedAt = baseTime.AddHours(4)
        };

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        repository.Setup(r => r.HasRegistrationAssessmentAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        repository.Setup(r => r.GetSourceDataAsync(plant, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelineSourceData(
                "Ocimum basilicum",
                "Albahaca",
                "Casa",
                "Balcón",
                [],
                [assessment],
                [],
                [],
                [],
                [],
                [careEvent],
                [linkedWateringTask, diagnosisTask]));

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object);
        var result = await service.GetAsync(plantId, userId);

        Assert.NotNull(result);
        Assert.Equal(3, result!.Milestones.Count);

        var first = result.Milestones[0];
        Assert.Equal(diagnosisTask.Id, first.Id);
        Assert.Equal("task", first.EntryType);
        Assert.False(first.CanAddObservation);
        Assert.Equal("Tarea cumplida (Diagnóstico)", first.Title);
        Assert.Equal("Recomendación", first.Source);
        Assert.Equal("Diagnóstico", first.ActionBadge);
        Assert.Equal("Cumplida", first.ExtraBadge);
        Assert.Equal("Indicaciones de la tarea", first.Protocol?.Title);
        Assert.Equal("Controlar posibles manchas.", first.Protocol?.Body);

        var second = result.Milestones[1];
        Assert.Equal(careEvent.Id, second.Id);
        Assert.Equal("care", second.EntryType);
        Assert.False(second.CanAddObservation);
        Assert.Equal("Cuidado registrado (Riego)", second.Title);
        Assert.Equal("Cuidado manual", second.Source);
        Assert.Equal("350 ml", second.ActionBadge);
        Assert.Equal("Tarea cumplida", second.ExtraBadge);
        Assert.Contains("Regar albahaca", second.Description);
        Assert.Contains("Sustrato húmedo parejo.", second.Description);
        Assert.Equal("Tarea: Regar albahaca", second.Protocol?.Title);

        var third = result.Milestones[2];
        Assert.Equal(assessment.Id, third.Id);
        Assert.Equal("assessment", third.EntryType);
        Assert.True(third.CanAddObservation);

        repository.VerifyAll();
    }

    [Fact]
    public async Task GetAsync_IncludesPendingTasksAsScheduledTimelineEntries()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var dueAt = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Tito"
        };
        var task = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            ActionType = "care",
            Title = "Cuidado diario",
            Instructions = "Revisar el sustrato.",
            Source = "recommendation",
            Status = "pending",
            DueAt = dueAt
        };

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        repository.Setup(r => r.HasRegistrationAssessmentAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        repository.Setup(r => r.GetSourceDataAsync(plant, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelineSourceData(
                null,
                null,
                "Casa",
                null,
                [],
                [],
                [],
                [],
                [],
                PendingTasks: [task]));

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object);
        var result = await service.GetAsync(plantId, userId);

        var milestone = Assert.Single(result!.Milestones);
        Assert.Equal(task.Id, milestone.Id);
        Assert.Equal(dueAt, milestone.OccurredAt);
        Assert.Equal("Tarea programada (Cuidado diario)", milestone.Title);
        Assert.Equal("Pendiente", milestone.ExtraBadge);
        Assert.Contains("está pendiente", milestone.Description);
        Assert.Equal("Revisar el sustrato.", milestone.Protocol?.Body);
        Assert.False(milestone.CanAddObservation);
        repository.VerifyAll();
    }

    [Fact]
    public async Task ExportPdfAsync_WhenFilterIsInvalid_ReturnsInvalidFilter()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var exporter = new Mock<IPlantTimelinePdfExporter>(MockBehavior.Strict);
        var service = new PlantTimelineService(repository.Object, unitOfWork.Object, pdfExporter: exporter.Object);

        var result = await service.ExportPdfAsync(Guid.NewGuid(), Guid.NewGuid(), "unknown");

        Assert.Equal(PlantTimelinePdfExportStatus.InvalidFilter, result.Status);
        Assert.Null(result.Content);
    }

    [Theory]
    [InlineData("seed")]
    [InlineData("seedling")]
    public async Task ExportPdfAsync_WhenPlantIsSeedOrSeedling_ReturnsUnsupportedLifecycle(string stage)
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var exporter = new Mock<IPlantTimelinePdfExporter>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Plant
            {
                Id = plantId,
                OwnerUserId = userId,
                Name = "Semilla",
                LifecycleStage = stage
            });

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object, pdfExporter: exporter.Object);

        var result = await service.ExportPdfAsync(plantId, userId, "all");

        Assert.Equal(PlantTimelinePdfExportStatus.UnsupportedLifecycle, result.Status);
        repository.VerifyAll();
    }

    [Fact]
    public async Task ExportPdfAsync_WhenFilterIsCare_ExportsOnlyCareAndTasksAndPreservesAssessmentStatus()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var exporter = new Mock<IPlantTimelinePdfExporter>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var baseTime = new DateTimeOffset(2026, 11, 20, 15, 0, 0, TimeSpan.Zero);

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Jazmín Chino",
            LifecycleStage = "mature",
            CreatedAt = baseTime.AddDays(-2)
        };

        var criticalAssessment = new HealthAssessment
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            HealthStatus = "critical",
            Summary = "Sustrato seco.",
            Source = "rule",
            TriggerCode = "sensor",
            AssessedAt = baseTime.AddHours(-2)
        };

        var careEvent = new CareEvent
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            CareType = "watering",
            Amount = 400m,
            Unit = "ml",
            Source = "manual",
            OccurredAt = baseTime
        };

        PlantTimelinePdfDocument? capturedDocument = null;
        exporter.Setup(e => e.Export(It.IsAny<PlantTimelinePdfDocument>()))
            .Callback<PlantTimelinePdfDocument>(doc => capturedDocument = doc)
            .Returns([0x25, 0x50, 0x44, 0x46]);

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        repository.Setup(r => r.HasRegistrationAssessmentAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        repository.Setup(r => r.GetSourceDataAsync(plant, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelineSourceData(
                "Jasminum polyanthum",
                "Jazmín chino",
                "Casa",
                "Balcón",
                [],
                [criticalAssessment],
                [],
                [],
                [],
                [],
                [careEvent],
                []));

        var service = new PlantTimelineService(repository.Object, unitOfWork.Object, pdfExporter: exporter.Object);
        var result = await service.ExportPdfAsync(plantId, userId, "care");

        Assert.Equal(PlantTimelinePdfExportStatus.Success, result.Status);
        Assert.NotNull(result.Content);
        Assert.StartsWith("botania-historial-jazmin-chino-", result.FileName);
        Assert.EndsWith(".pdf", result.FileName);
        Assert.NotNull(capturedDocument);
        Assert.Equal("care", capturedDocument!.FilterCode);
        Assert.Equal("Cuidados", capturedDocument.FilterLabel);
        Assert.Equal("critical", capturedDocument.CurrentStatus);
        Assert.Single(capturedDocument.Milestones);
        Assert.Equal("care", capturedDocument.Milestones[0].EntryType);
        Assert.Equal(0, capturedDocument.AssessmentCount);
        Assert.Equal(1, capturedDocument.CareAndTaskCount);
        repository.VerifyAll();
        exporter.VerifyAll();
    }

    [Fact]
    public async Task ExportPdfAsync_WhenPhotoFailsToLoad_StillGeneratesPdfWithoutImage()
    {
        var repository = new Mock<IPlantTimelineRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var photoStorage = new Mock<IPlantPhotoStorage>(MockBehavior.Strict);
        var exporter = new Mock<IPlantTimelinePdfExporter>(MockBehavior.Strict);
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var photoId = Guid.NewGuid();
        var assessedAt = new DateTimeOffset(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Monstera",
            LifecycleStage = "mature",
            CreatedAt = assessedAt
        };
        var photo = new PlantPhoto
        {
            Id = photoId,
            PlantId = plantId,
            Kind = "diagnosis",
            StorageKey = "https://res.cloudinary.com/demo/image/upload/broken.jpg",
            CapturedAt = assessedAt
        };
        var assessment = new HealthAssessment
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            PhotoId = photoId,
            HealthStatus = "healthy",
            Summary = "Sin novedades.",
            Source = "ai",
            TriggerCode = "photo_diagnosis",
            AssessedAt = assessedAt
        };

        photoStorage.Setup(s => s.OpenReadAsync(photo.StorageKey, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FileNotFoundException("Not found"));

        PlantTimelinePdfDocument? capturedDocument = null;
        exporter.Setup(e => e.Export(It.IsAny<PlantTimelinePdfDocument>()))
            .Callback<PlantTimelinePdfDocument>(doc => capturedDocument = doc)
            .Returns([0x25, 0x50, 0x44, 0x46]);

        repository.Setup(r => r.GetOwnedPlantAsync(plantId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);
        repository.Setup(r => r.HasRegistrationAssessmentAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        repository.Setup(r => r.GetSourceDataAsync(plant, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PlantTimelineSourceData(
                "Monstera deliciosa",
                "Monstera",
                "Casa",
                null,
                [photo],
                [assessment],
                [],
                [],
                []));

        var service = new PlantTimelineService(
            repository.Object,
            unitOfWork.Object,
            photoStorage: photoStorage.Object,
            pdfExporter: exporter.Object);

        var result = await service.ExportPdfAsync(plantId, userId, "photos");

        Assert.Equal(PlantTimelinePdfExportStatus.Success, result.Status);
        Assert.NotNull(capturedDocument);
        Assert.Single(capturedDocument!.Milestones);
        Assert.Null(capturedDocument.Milestones[0].PhotoBytes);
        repository.VerifyAll();
        exporter.VerifyAll();
    }
}

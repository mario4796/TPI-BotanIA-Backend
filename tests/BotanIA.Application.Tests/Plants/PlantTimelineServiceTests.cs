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
}

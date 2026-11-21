using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Guidance.Services;
using BotanIA.Application.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Guidance;

public sealed class EvaluationFeedbackServiceTests
{
    [Fact]
    public async Task UpsertFeedbackAsync_FollowUpEvaluation_CreatesAndInfersPlantId()
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        EvaluationFeedback? added = null;

        repository
            .Setup(r => r.GetAuthorizedEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Target(evaluationId, "follow_up", "completed", locationId, plantId));
        repository
            .Setup(r => r.GetAsync(evaluationId, userId, plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((EvaluationFeedback?)null);
        repository
            .Setup(r => r.AddAsync(It.IsAny<EvaluationFeedback>(), It.IsAny<CancellationToken>()))
            .Callback<EvaluationFeedback, CancellationToken>((feedback, _) => added = feedback)
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);
        var result = await service.UpsertFeedbackAsync(
            evaluationId,
            userId,
            new UpsertEvaluationFeedbackRequest(null, " USEFUL ", "Some", "  La moví al balcón.  "));

        Assert.Equal(EvaluationFeedbackStatus.Success, result.Status);
        Assert.NotNull(result.Value);
        Assert.NotNull(added);
        Assert.Equal(plantId, result.Value!.PlantId);
        Assert.Equal(locationId, result.Value.LocationId);
        Assert.Equal("useful", result.Value.Usefulness);
        Assert.Equal("some", result.Value.ActionTaken);
        Assert.Equal("La moví al balcón.", result.Value.Observation);
        repository.VerifyAll();
        unitOfWork.VerifyAll();
    }

    [Fact]
    public async Task UpsertFeedbackAsync_WhenFeedbackExists_UpdatesPreservingCreatedAt()
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var createdAt = DateTimeOffset.UtcNow.AddDays(-2);
        var existing = new EvaluationFeedback
        {
            Id = Guid.NewGuid(),
            EvaluationId = evaluationId,
            AuthorUserId = userId,
            LocationId = locationId,
            PlantId = plantId,
            Usefulness = "unsure",
            ActionTaken = "not_yet",
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

        repository
            .Setup(r => r.GetAuthorizedEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Target(evaluationId, "follow_up", "completed", locationId, plantId));
        repository
            .Setup(r => r.GetAsync(evaluationId, userId, plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);
        var result = await service.UpsertFeedbackAsync(
            evaluationId,
            userId,
            new UpsertEvaluationFeedbackRequest(plantId, "partial", "all", "Brotes nuevos"));

        Assert.Equal(EvaluationFeedbackStatus.Success, result.Status);
        Assert.Equal(existing.Id, result.Value!.Id);
        Assert.Equal(createdAt, result.Value.CreatedAt);
        Assert.True(result.Value.UpdatedAt > createdAt);
        Assert.Equal("partial", existing.Usefulness);
        Assert.Equal("all", existing.ActionTaken);
        Assert.Equal("Brotes nuevos", existing.Observation);
    }

    [Theory]
    [InlineData("invalid", null, null)]
    [InlineData(null, "invalid", null)]
    [InlineData(null, null, "   ")]
    public async Task UpsertFeedbackAsync_WithInvalidInput_ReturnsValidationError(
        string? usefulness,
        string? actionTaken,
        string? observation)
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);

        var result = await service.UpsertFeedbackAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new UpsertEvaluationFeedbackRequest(null, usefulness, actionTaken, observation));

        Assert.Equal(EvaluationFeedbackStatus.ValidationError, result.Status);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpsertFeedbackAsync_WhenObservationExceeds500Chars_ReturnsValidationError()
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);

        var result = await service.UpsertFeedbackAsync(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new UpsertEvaluationFeedbackRequest(null, null, null, new string('a', 501)));

        Assert.Equal(EvaluationFeedbackStatus.ValidationError, result.Status);
        repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpsertFeedbackAsync_WhenEvaluationNotCompletedOrIncompatible_ReturnsConflict()
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();

        repository
            .Setup(r => r.GetAuthorizedEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Target(evaluationId, "follow_up", "failed", locationId, plantId));

        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);
        var failedResult = await service.UpsertFeedbackAsync(
            evaluationId,
            userId,
            new UpsertEvaluationFeedbackRequest(null, "useful", null, null));

        Assert.Equal(EvaluationFeedbackStatus.Conflict, failedResult.Status);

        repository
            .Setup(r => r.GetAuthorizedEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Target(evaluationId, "species_identification", "completed", locationId, plantId));

        var speciesResult = await service.UpsertFeedbackAsync(
            evaluationId,
            userId,
            new UpsertEvaluationFeedbackRequest(null, "useful", null, null));

        Assert.Equal(EvaluationFeedbackStatus.Conflict, speciesResult.Status);
    }

    [Fact]
    public async Task UpsertFeedbackAsync_GardenEvaluation_ValidatesSnapshotScope()
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var includedPlantId = Guid.NewGuid();
        var omittedPlantId = Guid.NewGuid();

        repository
            .Setup(r => r.GetAuthorizedEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Target(
                evaluationId,
                "garden_evaluation",
                "completed",
                locationId,
                null,
                new HashSet<Guid> { includedPlantId }));
        repository
            .Setup(r => r.PlantBelongsToLocationAsync(omittedPlantId, locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);
        var rejected = await service.UpsertFeedbackAsync(
            evaluationId,
            userId,
            new UpsertEvaluationFeedbackRequest(omittedPlantId, "useful", null, null));

        Assert.Equal(EvaluationFeedbackStatus.ValidationError, rejected.Status);

        repository
            .Setup(r => r.GetAsync(evaluationId, userId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync((EvaluationFeedback?)null);
        repository
            .Setup(r => r.AddAsync(It.IsAny<EvaluationFeedback>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var acceptedGeneral = await service.UpsertFeedbackAsync(
            evaluationId,
            userId,
            new UpsertEvaluationFeedbackRequest(null, "partial", "some", "Moví las del balcón."));

        Assert.Equal(EvaluationFeedbackStatus.Success, acceptedGeneral.Status);
        Assert.Null(acceptedGeneral.Value!.PlantId);
    }

    [Fact]
    public async Task DeleteFeedbackAsync_IsIdempotentAndRemovesExisting()
    {
        var repository = new Mock<IEvaluationFeedbackRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        var userId = Guid.NewGuid();
        var evaluationId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var existing = new EvaluationFeedback
        {
            EvaluationId = evaluationId,
            AuthorUserId = userId,
            LocationId = locationId,
            PlantId = plantId,
            Usefulness = "not_useful"
        };

        repository
            .Setup(r => r.GetAuthorizedEvaluationAsync(evaluationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Target(evaluationId, "follow_up", "completed", locationId, plantId));
        repository
            .SetupSequence(r => r.GetAsync(evaluationId, userId, plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing)
            .ReturnsAsync((EvaluationFeedback?)null);
        repository.Setup(r => r.Remove(existing));
        unitOfWork
            .Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var service = new EvaluationFeedbackService(repository.Object, unitOfWork.Object);

        var firstDelete = await service.DeleteFeedbackAsync(evaluationId, userId, null);
        var secondDelete = await service.DeleteFeedbackAsync(evaluationId, userId, null);

        Assert.Equal(EvaluationFeedbackStatus.Success, firstDelete.Status);
        Assert.Equal(EvaluationFeedbackStatus.Success, secondDelete.Status);
        repository.Verify(r => r.Remove(existing), Times.Once);
        unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static AuthorizedEvaluationTarget Target(
        Guid evaluationId,
        string purpose,
        string status,
        Guid locationId,
        Guid? plantId,
        IReadOnlySet<Guid>? snapshotPlantIds = null) =>
        new(
            evaluationId,
            purpose,
            status,
            locationId,
            plantId,
            DateTimeOffset.UtcNow.AddMinutes(-5),
            DateTimeOffset.UtcNow,
            0.9m,
            "v1",
            "v1",
            null,
            snapshotPlantIds);
}

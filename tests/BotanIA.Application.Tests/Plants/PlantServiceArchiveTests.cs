using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantServiceArchiveTests
{
    private readonly Mock<IPlantRepository> _plantRepositoryMock = new();
    private readonly Mock<ISpeciesRepository> _speciesRepositoryMock = new();
    private readonly Mock<ILocationRepository> _locationRepositoryMock = new();
    private readonly Mock<IPlantPhotoRepository> _plantPhotoRepositoryMock = new();
    private readonly Mock<IPlantPhotoStorage> _plantPhotoStorageMock = new();
    private readonly Mock<IDevicePlantAssignmentRepository> _devicePlantAssignmentRepositoryMock = new();
    private readonly Mock<IPlantTaskRepository> _plantTaskRepositoryMock = new();
    private readonly Mock<IAiRunRepository> _aiRunRepositoryMock = new();
    private readonly Mock<IHealthAssessmentRepository> _healthAssessmentRepositoryMock = new();
    private readonly Mock<IPlantImageAnalyzer> _plantImageAnalyzerMock = new();
    private readonly Mock<IUnitOfWork> _unitOfWorkMock = new();

    private PlantService CreateService()
    {
        return new PlantService(
            _plantRepositoryMock.Object,
            _speciesRepositoryMock.Object,
            _locationRepositoryMock.Object,
            Mock.Of<ILocationAreaRepository>(),
            _plantPhotoRepositoryMock.Object,
            _plantPhotoStorageMock.Object,
            _devicePlantAssignmentRepositoryMock.Object,
            _plantTaskRepositoryMock.Object,
            _aiRunRepositoryMock.Object,
            _healthAssessmentRepositoryMock.Object,
            _plantImageAnalyzerMock.Object,
            _unitOfWorkMock.Object,
            Mock.Of<ICareEventRepository>(),
            Mock.Of<INotificationRepository>());
    }

    [Fact]
    public async Task ArchivePlantAsync_WhenPlantDoesNotExist_ReturnsNotFound()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Plant?)null);

        var service = CreateService();

        var result = await service.ArchivePlantAsync(plantId, userId);

        Assert.Equal(ArchivePlantResult.NotFound, result);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ArchivePlantAsync_WhenUserIsNotOwner_ReturnsNotFound()
    {
        var plantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = ownerId,
            Name = "Monstera"
        };

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var service = CreateService();

        var result = await service.ArchivePlantAsync(plantId, otherUserId);

        Assert.Equal(ArchivePlantResult.NotFound, result);
        Assert.Null(plant.ArchivedAt);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ArchivePlantAsync_WhenAlreadyArchived_ReturnsAlreadyArchived()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Ficus",
            ArchivedAt = DateTimeOffset.UtcNow.AddDays(-1)
        };

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var service = CreateService();

        var result = await service.ArchivePlantAsync(plantId, userId);

        Assert.Equal(ArchivePlantResult.AlreadyArchived, result);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ArchivePlantAsync_WhenActive_ArchivesAndClosesAssignmentsAndCancelsPendingTasks()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            Name = "Pothos",
            ArchivedAt = null
        };

        var activeAssignment = new DevicePlantAssignment
        {
            Id = Guid.NewGuid(),
            DeviceId = Guid.NewGuid(),
            PlantId = plantId,
            AssignedAt = DateTimeOffset.UtcNow.AddDays(-5),
            UnassignedAt = null
        };

        var pendingTask = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            ActionType = "water",
            Title = "Regar",
            Status = "pending"
        };

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        _devicePlantAssignmentRepositoryMock
            .Setup(r => r.GetActiveByPlantIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([activeAssignment]);

        _plantTaskRepositoryMock
            .Setup(r => r.GetPendingByPlantIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([pendingTask]);

        var service = CreateService();

        var result = await service.ArchivePlantAsync(plantId, userId);

        Assert.Equal(ArchivePlantResult.Success, result);
        Assert.NotNull(plant.ArchivedAt);
        Assert.NotNull(activeAssignment.UnassignedAt);
        Assert.Equal("cancelled", pendingTask.Status);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UnarchivePlantAsync_WhenPlantDoesNotExist_ReturnsNotFound()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Plant?)null);

        var service = CreateService();

        var result = await service.UnarchivePlantAsync(plantId, userId);

        Assert.Equal(UnarchivePlantResult.NotFound, result);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnarchivePlantAsync_WhenUserIsNotOwner_ReturnsNotFound()
    {
        var plantId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = ownerId,
            ArchivedAt = DateTimeOffset.UtcNow
        };

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var service = CreateService();

        var result = await service.UnarchivePlantAsync(plantId, otherUserId);

        Assert.Equal(UnarchivePlantResult.NotFound, result);
        Assert.NotNull(plant.ArchivedAt);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnarchivePlantAsync_WhenPlantIsNotArchived_ReturnsNotArchived()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            ArchivedAt = null
        };

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var service = CreateService();

        var result = await service.UnarchivePlantAsync(plantId, userId);

        Assert.Equal(UnarchivePlantResult.NotArchived, result);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnarchivePlantAsync_WhenArchived_RestoresPlantSuccessfully()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();

        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            ArchivedAt = DateTimeOffset.UtcNow.AddDays(-2)
        };

        _plantRepositoryMock
            .Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var service = CreateService();

        var result = await service.UnarchivePlantAsync(plantId, userId);

        Assert.Equal(UnarchivePlantResult.Success, result);
        Assert.Null(plant.ArchivedAt);
        _unitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}

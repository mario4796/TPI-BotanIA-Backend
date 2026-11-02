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

public sealed class PlantServiceSeedWateringTests
{
    private readonly Mock<IPlantRepository> _plantRepoMock = new();
    private readonly Mock<IPlantTaskRepository> _plantTaskRepoMock = new();
    private readonly Mock<INotificationRepository> _notificationRepoMock = new();
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly PlantService _plantService;

    public PlantServiceSeedWateringTests()
    {
        _plantService = new PlantService(
            _plantRepoMock.Object,
            Mock.Of<ISpeciesRepository>(),
            Mock.Of<ILocationRepository>(),
            Mock.Of<ILocationAreaRepository>(),
            Mock.Of<IPlantPhotoRepository>(),
            Mock.Of<IPlantPhotoStorage>(),
            Mock.Of<IDevicePlantAssignmentRepository>(),
            _plantTaskRepoMock.Object,
            Mock.Of<IAiRunRepository>(),
            Mock.Of<IHealthAssessmentRepository>(),
            Mock.Of<IPlantImageAnalyzer>(),
            _uowMock.Object,
            Mock.Of<ICareEventRepository>(),
            _notificationRepoMock.Object);
    }

    [Fact]
    public async Task Given_PlantaValida_When_ConfirmSeedWateringAsync_Then_RetornaTrueYGuardaEvento()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant { Id = plantId, OwnerUserId = userId, LifecycleStage = "seed", ArchivedAt = null };
        var task = new PlantTask
        {
            Id = Guid.NewGuid(),
            PlantId = plantId,
            ActionType = "water",
            Title = "Confirmar humedad",
            Status = "pending"
        };

        _plantRepoMock.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        CareEvent? eventoGuardado = null;
        _plantRepoMock.Setup(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()))
            .Callback<CareEvent, CancellationToken>((ce, _) => eventoGuardado = ce)
            .Returns(Task.CompletedTask);
        _plantTaskRepoMock
            .Setup(r => r.GetNextPendingAsync(plantId, "water", It.IsAny<CancellationToken>()))
            .ReturnsAsync(task);
        _notificationRepoMock
            .Setup(r => r.ResolveTaskNotificationAsync(task.Id, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var result = await _plantService.ConfirmSeedWateringAsync(plantId, userId);

        Assert.True(result);
        Assert.NotNull(eventoGuardado);
        Assert.Equal("watering", eventoGuardado.CareType);
        Assert.Equal("completed", task.Status);
        Assert.Equal(eventoGuardado.Id, task.CompletedByCareEventId);
        _notificationRepoMock.Verify(r => r.ResolveTaskNotificationAsync(
            task.Id,
            It.IsAny<DateTimeOffset>(),
            It.IsAny<CancellationToken>()), Times.Once);
        _plantRepoMock.Verify(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()), Times.Once);
        _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Given_PlantaArchivadaOAjena_When_ConfirmSeedWateringAsync_Then_RetornaFalseYNoGuardaEvento()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var wrongUserId = Guid.NewGuid();
        var plant = new Plant { Id = plantId, OwnerUserId = wrongUserId, ArchivedAt = null };

        _plantRepoMock.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var result = await _plantService.ConfirmSeedWateringAsync(plantId, userId);

        Assert.False(result);
        _plantRepoMock.Verify(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()), Times.Never);
        _uowMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SeedlingSinLosTresHitos_When_RegisterTransplantAsync_Then_RechazaElTrasplante()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LifecycleStage = "seedling",
            CotyledonsUnfoldedAt = DateTimeOffset.UtcNow
        };
        _plantRepoMock.Setup(repository => repository.GetByIdAsync(
                plantId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _plantService.TransplantPlantAsync(plantId, userId));

        Assert.Contains("tres hitos", exception.Message);
        Assert.Equal("seedling", plant.LifecycleStage);
        _uowMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Given_SeedlingConLosTresHitos_When_RegisterTransplantAsync_Then_AvanzalaEtapa()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var plant = new Plant
        {
            Id = plantId,
            OwnerUserId = userId,
            LifecycleStage = "seedling",
            CotyledonsUnfoldedAt = now.AddDays(-10),
            TrueLeavesAppearedAt = now.AddDays(-5),
            StemHardenedAt = now.AddDays(-1)
        };
        _plantRepoMock.Setup(repository => repository.GetByIdAsync(
                plantId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        var result = await _plantService.TransplantPlantAsync(plantId, userId);

        Assert.True(result);
        Assert.Equal("juvenile", plant.LifecycleStage);
        Assert.NotNull(plant.TransplantedAt);
        _uowMock.Verify(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }
}

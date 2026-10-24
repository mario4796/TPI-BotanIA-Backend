using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Plants;

public sealed class PlantServiceSeedWateringTests
{
    private readonly Mock<IPlantRepository> _plantRepoMock = new();
    private readonly Mock<IUnitOfWork> _uowMock = new();
    private readonly PlantService _plantService;

    public PlantServiceSeedWateringTests()
    {
        _plantService = new PlantService(
            _plantRepoMock.Object,
            Mock.Of<ISpeciesRepository>(),
            Mock.Of<ILocationRepository>(),
            Mock.Of<IPlantPhotoRepository>(),
            Mock.Of<IPlantPhotoStorage>(),
            Mock.Of<IDevicePlantAssignmentRepository>(),
            Mock.Of<IPlantTaskRepository>(),
            Mock.Of<IAiRunRepository>(),
            Mock.Of<IHealthAssessmentRepository>(),
            Mock.Of<IPlantImageAnalyzer>(),
            _uowMock.Object);
    }

    [Fact]
    public async Task Given_PlantaValida_When_ConfirmSeedWateringAsync_Then_RetornaTrueYGuardaEvento()
    {
        var plantId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var plant = new Plant { Id = plantId, OwnerUserId = userId, ArchivedAt = null };

        _plantRepoMock.Setup(r => r.GetByIdAsync(plantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(plant);

        CareEvent? eventoGuardado = null;
        _plantRepoMock.Setup(r => r.AddCareEventAsync(It.IsAny<CareEvent>(), It.IsAny<CancellationToken>()))
            .Callback<CareEvent, CancellationToken>((ce, _) => eventoGuardado = ce)
            .Returns(Task.CompletedTask);

        var result = await _plantService.ConfirmSeedWateringAsync(plantId, userId);

        Assert.True(result);
        Assert.NotNull(eventoGuardado);
        Assert.Equal("watering", eventoGuardado.CareType);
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
}

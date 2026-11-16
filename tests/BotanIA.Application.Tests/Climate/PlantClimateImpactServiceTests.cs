using BotanIA.Application.Climate;
using BotanIA.Application.Plants;
using BotanIA.Application.Plants.Interfaces;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class PlantClimateImpactServiceTests
{
    [Fact]
    public async Task queAlHaberUnaTormentaOrdenePrimeroLaPlantaMasExpuesta()
    {
        // Given
        var locationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var outdoorPlant = Candidate("Albahaca exterior", "Ocimum basilicum", "outdoor");
        var indoorPlant = Candidate("Monstera interior", "Monstera deliciosa", "indoor");
        var plantRepositoryMock = new Mock<IPlantReadRepository>(MockBehavior.Strict);
        plantRepositoryMock
            .Setup(repository => repository.GetClimateCandidatesByLocationIdAsync(
                locationId,
                userId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([indoorPlant, outdoorPlant]);
        var weatherServiceMock = new Mock<IWeatherService>(MockBehavior.Strict);
        weatherServiceMock
            .Setup(weatherService => weatherService.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Weather(locationId, conditionCode: 201));
        var service = new PlantClimateImpactService(
            plantRepositoryMock.Object,
            weatherServiceMock.Object);

        // When
        var result = await service.GetByLocationIdAsync(locationId, userId);

        // Then
        Assert.Equal(outdoorPlant.PlantId, result[0].PlantId);
        Assert.Equal("urgent", result[0].Priority);
        Assert.Equal("informational", result[1].Priority);
        plantRepositoryMock.Verify(repository => repository.GetClimateCandidatesByLocationIdAsync(
            locationId,
            userId,
            It.IsAny<CancellationToken>()), Times.Once);
        weatherServiceMock.Verify(weatherService => weatherService.GetByLocationIdAsync(
            locationId,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlHaberFrioUseElUmbralTipadoDeLaEspecie()
    {
        // Given
        var locationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var basil = Candidate("Albahaca", "Ocimum basilicum", "covered");
        var plantRepositoryMock = new Mock<IPlantReadRepository>(MockBehavior.Strict);
        plantRepositoryMock
            .Setup(repository => repository.GetClimateCandidatesByLocationIdAsync(
                locationId,
                userId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([basil]);
        var weatherServiceMock = new Mock<IWeatherService>(MockBehavior.Strict);
        weatherServiceMock
            .Setup(weatherService => weatherService.GetByLocationIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(Weather(locationId, temperature: 4));
        var service = new PlantClimateImpactService(
            plantRepositoryMock.Object,
            weatherServiceMock.Object);

        // When
        var result = await service.GetByLocationIdAsync(locationId, userId);

        // Then
        var impact = Assert.Single(result);
        Assert.Equal("urgent", impact.Priority);
        Assert.Equal("Protegela del frío", impact.Title);
        plantRepositoryMock.Verify(repository => repository.GetClimateCandidatesByLocationIdAsync(
            locationId,
            userId,
            It.IsAny<CancellationToken>()), Times.Once);
        weatherServiceMock.Verify(weatherService => weatherService.GetByLocationIdAsync(
            locationId,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queNoIncluyaSemillasEnLosRiesgosClimaticos()
    {
        var locationId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var seed = Candidate("Semilla", "Ocimum basilicum", "outdoor", "seed");
        var plantRepositoryMock = new Mock<IPlantReadRepository>(MockBehavior.Strict);
        plantRepositoryMock
            .Setup(repository => repository.GetClimateCandidatesByLocationIdAsync(
                locationId,
                userId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync([seed]);
        var weatherServiceMock = new Mock<IWeatherService>(MockBehavior.Strict);
        var service = new PlantClimateImpactService(
            plantRepositoryMock.Object,
            weatherServiceMock.Object);

        var result = await service.GetByLocationIdAsync(locationId, userId);

        Assert.Empty(result);
        weatherServiceMock.Verify(weatherService => weatherService.GetByLocationIdAsync(
            It.IsAny<Guid>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    private static PlantClimateCandidateDto Candidate(
        string name,
        string scientificName,
        string environment,
        string lifecycleStage = "mature") =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, name, scientificName, "Casa", environment, lifecycleStage, null);

    private static WeatherDto Weather(
        Guid locationId,
        decimal temperature = 20,
        int conditionCode = 800) =>
        new(
            new WeatherLocationDto(
                locationId,
                "Casa",
                "Buenos Aires",
                "CABA",
                "AR",
                -34.6037m,
                -58.3816m,
                "America/Argentina/Buenos_Aires"),
            new CurrentWeatherDto(
                DateTimeOffset.UtcNow,
                temperature,
                temperature,
                60,
                1013,
                10,
                180,
                20,
                10_000,
                null,
                conditionCode,
                "Test",
                "test",
                "01d"),
            [],
            [],
            DateTimeOffset.UtcNow,
            "Test");

}

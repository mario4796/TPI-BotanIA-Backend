using BotanIA.Application.Climate;
using BotanIA.Application.Locations;
using BotanIA.Application.ApiUsage;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class WeatherServiceTests
{
    [Fact]
    public async Task queAlConsultarUnaUbicacionMapeeElClimaYConstruyaElPronosticoDiario()
    {
        // Given
        var location = new Location
        {
            Id = Guid.NewGuid(),
            OwnerUserId = Guid.NewGuid(),
            Name = "Casa",
            City = "Buenos Aires",
            Province = "CABA",
            Latitude = -34.6037m,
            Longitude = -58.3816m,
            TimeZone = "America/Argentina/Buenos_Aires"
        };
        var forecast = new[]
        {
            Period("2026-10-08T12:00:00Z", 16, 20, "Clouds"),
            Period("2026-10-08T15:00:00Z", 22, 70, "Rain"),
            Period("2026-10-09T12:00:00Z", 19, 10, "Clear")
        };
        var snapshot = Snapshot(forecast);
        var locationRepositoryMock = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepositoryMock
            .Setup(repository => repository.GetByIdAsync(
                location.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);
        var weatherProviderMock = new Mock<IWeatherProvider>(MockBehavior.Strict);
        weatherProviderMock
            .Setup(provider => provider.GetAsync(
                location.Latitude,
                location.Longitude,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(snapshot);
        var service = new WeatherService(
            locationRepositoryMock.Object,
            weatherProviderMock.Object,
            UsageTracker());

        // When
        var result = await service.GetByLocationIdAsync(location.Id);

        // Then
        Assert.Equal(location.Id, result.Location.Id);
        Assert.Equal("Buenos Aires", result.Location.City);
        Assert.Equal(2, result.DailyForecast.Count);
        Assert.Equal(16, result.DailyForecast[0].MinimumTemperatureCelsius);
        Assert.Equal(22, result.DailyForecast[0].MaximumTemperatureCelsius);
        Assert.Equal(70, result.DailyForecast[0].RainProbabilityPercent);
        Assert.Equal("OpenWeather", result.Source);
        locationRepositoryMock.Verify(repository => repository.GetByIdAsync(
            location.Id,
            It.IsAny<CancellationToken>()), Times.Once);
        weatherProviderMock.Verify(provider => provider.GetAsync(
            -34.6037m,
            -58.3816m,
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlConsultarUnaUbicacionInexistenteLanceLaExcepcionCorrespondiente()
    {
        // Given
        var locationId = Guid.NewGuid();
        var locationRepositoryMock = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepositoryMock
            .Setup(repository => repository.GetByIdAsync(
                locationId,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        var weatherProviderMock = new Mock<IWeatherProvider>(MockBehavior.Strict);
        var service = new WeatherService(
            locationRepositoryMock.Object,
            weatherProviderMock.Object,
            UsageTracker());

        // When
        var exception = await Record.ExceptionAsync(
            () => service.GetByLocationIdAsync(locationId));

        // Then
        Assert.IsType<WeatherLocationNotFoundException>(exception);
        weatherProviderMock.Verify(provider => provider.GetAsync(
            It.IsAny<decimal>(),
            It.IsAny<decimal>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlConsultarUnaUbicacionSinCoordenadasLanceLaExcepcionCorrespondiente()
    {
        // Given
        var location = new Location
        {
            Id = Guid.NewGuid(),
            OwnerUserId = Guid.NewGuid(),
            Name = "Casa"
        };
        var locationRepositoryMock = new Mock<ILocationRepository>(MockBehavior.Strict);
        locationRepositoryMock
            .Setup(repository => repository.GetByIdAsync(
                location.Id,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(location);
        var weatherProviderMock = new Mock<IWeatherProvider>(MockBehavior.Strict);
        var service = new WeatherService(
            locationRepositoryMock.Object,
            weatherProviderMock.Object,
            UsageTracker());

        // When
        var exception = await Record.ExceptionAsync(
            () => service.GetByLocationIdAsync(location.Id));

        // Then
        Assert.IsType<WeatherLocationCoordinatesMissingException>(exception);
        weatherProviderMock.Verify(provider => provider.GetAsync(
            It.IsAny<decimal>(),
            It.IsAny<decimal>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    private static ForecastPeriodDto Period(
        string timestamp,
        decimal temperature,
        int rainProbability,
        string condition) =>
        new(
            DateTimeOffset.Parse(timestamp),
            temperature,
            temperature,
            60,
            1013,
            10,
            180,
            rainProbability,
            null,
            800,
            condition,
            condition,
            "01d");

    private static WeatherProviderSnapshot Snapshot(IReadOnlyList<ForecastPeriodDto> forecast) =>
        new(
            new CurrentWeatherDto(
                DateTimeOffset.Parse("2026-10-08T12:00:00Z"),
                20,
                20,
                60,
                1013,
                10,
                180,
                10,
                10_000,
                null,
                800,
                "Clear",
                "cielo claro",
                "01d"),
            forecast,
            DateTimeOffset.Parse("2026-10-08T12:00:00Z"),
            "OpenWeather");

    private static IApiUsageTracker UsageTracker()
    {
        var tracker = new Mock<IApiUsageTracker>(MockBehavior.Strict);
        tracker
            .Setup(item => item.RegisterUsageAsync(
                "OpenWeather",
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        return tracker.Object;
    }

}

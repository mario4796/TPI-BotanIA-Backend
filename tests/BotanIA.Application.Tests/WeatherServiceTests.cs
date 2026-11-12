using BotanIA.Application.Climate;
using BotanIA.Application.Locations;
using BotanIA.Application.ApiUsage;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests;

public sealed class WeatherServiceTests_ImplementAI
{
    [Fact]
    public async Task queAlConsultarUnaUbicacionMapeeElClimaYConstruyaElPronosticoDiario()
    {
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
        var provider = new FakeWeatherProvider(Snapshot(forecast));
        var service = new WeatherService(
            new FakeLocationRepository(location),
            provider,
            UsageTracker());

        var result = await service.GetByLocationIdAsync(location.Id);

        Assert.Equal(location.Id, result.Location.Id);
        Assert.Equal("Buenos Aires", result.Location.City);
        Assert.Equal(2, result.DailyForecast.Count);
        Assert.Equal(16, result.DailyForecast[0].MinimumTemperatureCelsius);
        Assert.Equal(22, result.DailyForecast[0].MaximumTemperatureCelsius);
        Assert.Equal(70, result.DailyForecast[0].RainProbabilityPercent);
        Assert.Equal("OpenWeather", result.Source);
        Assert.Equal((-34.6037m, -58.3816m), provider.RequestedCoordinates);
    }

    [Fact]
    public async Task queAlConsultarUnaUbicacionInexistenteLanceExcepcion()
    {
        var service = new WeatherService(
            new FakeLocationRepository(null),
            new FakeWeatherProvider(Snapshot([])),
            UsageTracker());

        await Assert.ThrowsAsync<WeatherLocationNotFoundException>(
            () => service.GetByLocationIdAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task queAlConsultarUnaUbicacionSinCoordenadasLanceExcepcion()
    {
        var location = new Location
        {
            Id = Guid.NewGuid(),
            OwnerUserId = Guid.NewGuid(),
            Name = "Casa"
        };
        var service = new WeatherService(
            new FakeLocationRepository(location),
            new FakeWeatherProvider(Snapshot([])),
            UsageTracker());

        await Assert.ThrowsAsync<WeatherLocationCoordinatesMissingException>(
            () => service.GetByLocationIdAsync(location.Id));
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

    private sealed class FakeLocationRepository(Location? location) : ILocationRepository
    {
        public Task<Location?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(location?.Id == id ? location : null);

        public Task<IEnumerable<Location>> GetAllByUserIdAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IEnumerable<Location>>(
                location?.OwnerUserId == ownerUserId ? [location] : []);

        public Task<Location?> GetByOwnerAndNameAsync(
            Guid ownerUserId,
            string name,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(
                location?.OwnerUserId == ownerUserId
                && string.Equals(location.Name, name, StringComparison.OrdinalIgnoreCase)
                    ? location
                    : null);

        public Task AddAsync(Location newLocation, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeWeatherProvider(WeatherProviderSnapshot snapshot) : IWeatherProvider
    {
        public (decimal Latitude, decimal Longitude)? RequestedCoordinates { get; private set; }

        public Task<WeatherProviderSnapshot> GetAsync(
            decimal latitude,
            decimal longitude,
            CancellationToken cancellationToken = default)
        {
            RequestedCoordinates = (latitude, longitude);
            return Task.FromResult(snapshot);
        }
    }
}

using System.Net;
using BotanIA.Application.Climate;
using BotanIA.Application.Climate.DTOs;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class WeatherControllerTests
{
    [Fact]
    public async Task queAlConsultarElClimaSinUbicacionPropiaRetorneNoEncontrado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.LocationRepository.Setup(r => r.GetByIdAndOwnerAsync(locationId, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/weather/locations/{locationId}")).StatusCode);
        app.Weather.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarElClimaDistingaElExitoDeLasCoordenadasFaltantesYLaFallaDelProveedor()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var ok = Guid.NewGuid();
        var missingCoordinates = Guid.NewGuid();
        var unavailable = Guid.NewGuid();
        app.LocationRepository.Setup(r => r.GetByIdAndOwnerAsync(It.IsAny<Guid>(), user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Location { OwnerUserId = user, Name = "Casa" });
        app.Weather.Setup(s => s.GetByLocationIdAsync(ok, It.IsAny<CancellationToken>())).ReturnsAsync(Weather(ok));
        app.Weather.Setup(s => s.GetByLocationIdAsync(missingCoordinates, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new WeatherLocationCoordinatesMissingException(missingCoordinates));
        app.Weather.Setup(s => s.GetByLocationIdAsync(unavailable, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new WeatherProviderException("OpenWeather no responde"));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/weather/locations/{ok}")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync($"/api/weather/locations/{missingCoordinates}")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync($"/api/weather/locations/{unavailable}")).StatusCode);
    }

    [Fact]
    public async Task queAlConsultarElImpactoClimaticoRetorneExitoONoEncontradoSegunLaUbicacion()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.LocationRepository.Setup(r => r.GetByIdAndOwnerAsync(locationId, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Location { Id = locationId, OwnerUserId = user, Name = "Casa" });
        app.LocationRepository.Setup(r => r.GetByIdAndOwnerAsync(missing, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Location?)null);
        app.ClimateImpacts.Setup(s => s.GetByLocationIdAsync(locationId, user, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/weather/locations/{locationId}/plant-impacts")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/weather/locations/{missing}/plant-impacts")).StatusCode);
    }

    private static WeatherDto Weather(Guid locationId) => new(
        new WeatherLocationDto(locationId, "Casa", "CABA", "CABA", "AR", -34.6m, -58.4m, "America/Argentina/Buenos_Aires"),
        new CurrentWeatherDto(DateTimeOffset.UtcNow, 20, 20, 60, 1013, 10, 180, 20, 10000, null, 800, "Clear", "cielo claro", "01d"),
        [],
        [],
        DateTimeOffset.UtcNow,
        "Test");
}

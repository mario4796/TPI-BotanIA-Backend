using System.Net;
using System.Net.Http;
using BotanIA.Application.Locations;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class GeographyControllerTests
{
    [Fact]
    public async Task queAlConsultarProvinciasYLocalidadesRetorneEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        app.Geography.Setup(g => g.GetProvincesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([new ProvinceDto("02", "Ciudad Autónoma de Buenos Aires")]);
        app.Geography.Setup(g => g.GetLocalitiesAsync("02", It.IsAny<CancellationToken>()))
            .ReturnsAsync([new LocalityDto("1", "Palermo", "02", "Ciudad Autónoma de Buenos Aires", -34.58m, -58.43m)]);
        using var client = app.Client();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/geography/provinces")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/geography/provinces/02/localities")).StatusCode);
    }

    [Fact]
    public async Task queAlFallarElProveedorGeograficoRetorneServicioNoDisponible()
    {
        using var app = new ApiTestFactory();
        app.Geography.Setup(g => g.GetProvincesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Georef no responde"));
        app.Geography.Setup(g => g.GetLocalitiesAsync("02", It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Georef no responde"));
        using var client = app.Client();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/geography/provinces")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/api/geography/provinces/02/localities")).StatusCode);
    }
}

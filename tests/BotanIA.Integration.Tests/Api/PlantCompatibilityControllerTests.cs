using System.Net;
using BotanIA.Application.Plants.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class PlantCompatibilityControllerTests
{
    [Fact]
    public async Task queAlConsultarCompatibilidadSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        var locationId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync($"/api/plantcompatibility/species/Ocimum%20basilicum?locationId={locationId}")).StatusCode);
        app.Compatibility.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarCompatibilidadRetorneLosDatosConEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.Compatibility.Setup(s => s.GetLocationAreaCompatibilityByScientificNameAsync("Ocimum basilicum", user, locationId))
            .ReturnsAsync([new LocationAreaCompatibilityDto { LocationId = Guid.NewGuid(), LocationName = "Balcón" }]);
        using var client = app.AuthenticatedClient(user);

        var response = await client.GetAsync($"/api/plantcompatibility/species/{Uri.EscapeDataString("Ocimum basilicum")}?locationId={locationId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Balcón", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task queAlConsultarCompatibilidadDeUnaEspecieInexistenteRetorneNoEncontrado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.Compatibility.Setup(s => s.GetLocationAreaCompatibilityByScientificNameAsync("Inventada vulgaris", user, locationId))
            .ReturnsAsync((List<LocationAreaCompatibilityDto>?)null);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/plantcompatibility/species/{Uri.EscapeDataString("Inventada vulgaris")}?locationId={locationId}")).StatusCode);
    }
}

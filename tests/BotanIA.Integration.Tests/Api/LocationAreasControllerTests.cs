using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Locations;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class LocationAreasControllerTests
{
    [Fact]
    public async Task queAlConsultarAmbientesSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        var locationId = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync($"/api/locations/{locationId}/areas")).StatusCode);
        app.Areas.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarAmbientesRetorneSusDatosConEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.Areas.Setup(s => s.GetMineByLocationAsync(locationId, user, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new LocationAreaDto(Guid.NewGuid(), locationId, "Balcón", "interior", "sol")]);
        using var client = app.AuthenticatedClient(user);

        var response = await client.GetAsync($"/api/locations/{locationId}/areas");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Balcón", (await response.Content.ReadFromJsonAsync<LocationAreaDto[]>())![0].Name);
    }

    [Fact]
    public async Task queAlCrearUnAmbienteAceptadoPorElServicioRetorneCreado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.Areas.Setup(s => s.CreateAsync(locationId, user, It.Is<CreateLocationAreaRequest>(r => r.Name == "Balcón"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new LocationAreaDto(Guid.NewGuid(), locationId, "Balcón", "interior", null));
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsJsonAsync($"/api/locations/{locationId}/areas", new CreateLocationAreaRequest("Balcón", "interior"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task queAlRechazarElServicioUnAmbienteRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.Areas.Setup(s => s.CreateAsync(locationId, user, It.IsAny<CreateLocationAreaRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Ya existe un ambiente activo con ese nombre."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync($"/api/locations/{locationId}/areas", new CreateLocationAreaRequest("Balcón"))).StatusCode);
    }
}

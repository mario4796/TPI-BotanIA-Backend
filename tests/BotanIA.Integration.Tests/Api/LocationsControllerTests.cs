using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Locations;
using BotanIA.Application.Plans;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class LocationsControllerTests
{
    [Fact]
    public async Task queAlConsultarDomiciliosSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync("/api/locations")).StatusCode);
        app.Locations.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarMisDomiciliosRetorneSusDatosConEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Locations.Setup(s => s.GetMineAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync([Location("Casa")]);
        using var client = app.AuthenticatedClient(user);

        var response = await client.GetAsync("/api/locations");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Casa", (await response.Content.ReadFromJsonAsync<LocationDto[]>())![0].Name);
    }

    [Fact]
    public async Task queAlCrearUnDomicilioAceptadoPorElServicioRetorneCreado()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Locations.Setup(s => s.CreateAsync(user, It.Is<CreateLocationRequest>(r => r.Name == "Casa"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Location("Casa"));
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsJsonAsync("/api/locations", new CreateLocationRequest("Casa", "02", "1", true));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task queAlRechazarElServicioUnDomicilioRetorneSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Locations.Setup(s => s.CreateAsync(user, It.IsAny<CreateLocationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Ya existe un domicilio activo con ese nombre."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/locations", new CreateLocationRequest("Casa", "02", "1"))).StatusCode);
    }

    [Fact]
    public async Task queAlSuperarElLimiteDeDomiciliosDelPlanGratuitoRetorneProhibido()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Locations.Setup(s => s.CreateAsync(user, It.IsAny<CreateLocationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PlanLimitExceededException(PlanErrorCodes.LocationLimitReached, PlanFeatures.MultipleLocations, "Solo 1 domicilio gratis", 1, 1));
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsJsonAsync("/api/locations", new CreateLocationRequest("Quinta", "02", "1"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains(PlanErrorCodes.LocationLimitReached, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task queAlMarcarUnDomicilioPredeterminadoRetorneSinContenidoONoEncontradoSegunElServicio()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var found = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.Locations.Setup(s => s.SetDefaultAsync(found, user, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        app.Locations.Setup(s => s.SetDefaultAsync(missing, user, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsync($"/api/locations/{found}/default", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsync($"/api/locations/{missing}/default", null)).StatusCode);
    }

    [Fact]
    public async Task queAlActualizarUnDomicilioRetorneOkNoEncontradoOSolicitudIncorrecta()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var found = Guid.NewGuid();
        var missing = Guid.NewGuid();
        var invalid = Guid.NewGuid();
        app.Locations.Setup(s => s.UpdateAsync(found, user, It.Is<UpdateLocationRequest>(r => r.Name == "Casa" && r.LocalityId == "2"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Location("Casa"));
        app.Locations.Setup(s => s.UpdateAsync(missing, user, It.IsAny<UpdateLocationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((LocationDto?)null);
        app.Locations.Setup(s => s.UpdateAsync(invalid, user, It.IsAny<UpdateLocationRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Ya existe un domicilio activo con ese nombre."));
        using var client = app.AuthenticatedClient(user);

        var okResponse = await client.PutAsJsonAsync($"/api/locations/{found}", new UpdateLocationRequest("Casa", "06", "2", true));
        var notFoundResponse = await client.PutAsJsonAsync($"/api/locations/{missing}", new UpdateLocationRequest("Casa", "06", "2", true));
        var badRequestResponse = await client.PutAsJsonAsync($"/api/locations/{invalid}", new UpdateLocationRequest("Oficina", "06", "2", true));

        Assert.Equal(HttpStatusCode.OK, okResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notFoundResponse.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badRequestResponse.StatusCode);
    }

    private static LocationDto Location(string name) =>
        new(Guid.NewGuid(), name, "02", "CABA", "1", "Palermo", -34.58m, -58.43m, "America/Argentina/Buenos_Aires", true);
}

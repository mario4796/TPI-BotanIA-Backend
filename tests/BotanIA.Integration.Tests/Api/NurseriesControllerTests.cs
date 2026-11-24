using System.Net;
using BotanIA.Application.ApiUsage;
using BotanIA.Application.Nurseries;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class NurseriesControllerTests
{
    [Fact]
    public async Task queAlConsultarViverosCercanosSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync("/api/nurseries/nearby")).StatusCode);
        app.Nurseries.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlConsultarViverosCercanosDistingaElExitoDelOrigenInexistenteYLaUbicacionFaltante()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.Nurseries.Setup(s => s.GetNearbyAsync(user, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NearbyNurseriesDto(new NurseryOriginDto(locationId, "Casa", "CABA", -34m, -58m), 10, []));
        app.Nurseries.Setup(s => s.GetNearbyAsync(user, missing, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NurseryOriginNotFoundException(missing));
        app.Nurseries.Setup(s => s.GetNearbyAsync(user, locationId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NurseryLocationMissingException(user));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/nurseries/nearby")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/nurseries/nearby?locationId={missing}")).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await client.GetAsync($"/api/nurseries/nearby?locationId={locationId}")).StatusCode);
    }

    [Fact]
    public async Task queAlConsultarOpinionesRetorneLaListaVaciaONoEncontradoSegunElVivero()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var nurseryId = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.Nurseries.Setup(s => s.GetReviewsAsync(nurseryId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new NurseryReviewsDto(nurseryId, "Vivero La Raíz", null, 0, []));
        app.Nurseries.Setup(s => s.GetReviewsAsync(missing, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NurseryNotFoundException(missing));
        using var client = app.AuthenticatedClient(user);

        var ok = await client.GetAsync($"/api/nurseries/{nurseryId}/reviews");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("[]", await ok.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/nurseries/{missing}/reviews")).StatusCode);
    }

    [Fact]
    public async Task queAlConsultarViverosCercanosDistingaElLimiteDiarioDeLaCaidaDeGoogle()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Nurseries.Setup(s => s.GetNearbyAsync(user, null, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new ApiUsageLimitReachedException("GooglePlaces", 50));
        app.Nurseries.Setup(s => s.GetReviewsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NurseryPlacesUnavailableException("Google Places no está configurado. Falta GooglePlaces:ApiKey."));
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/nurseries/nearby")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync($"/api/nurseries/{Guid.NewGuid()}/reviews")).StatusCode);
    }
}

using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Guidance.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class OutbreaksControllerTests
{
    [Fact]
    public async Task queRechaceConsultasSinAutenticarCon401()
    {
        using var factory = new ApiTestFactory();
        using var client = factory.Client();

        var response = await client.GetAsync("/api/outbreaks/active");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task queDevuelvaFocosActivosAnonimosParaElDomicilioDelUsuario()
    {
        using var factory = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        var outbreakId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        factory.OutbreakQuery
            .Setup(s => s.GetActiveForLocationAsync(locationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ActiveOutbreaksQueryResult(
                ActiveOutbreaksQueryStatus.Success,
                [
                    new ActiveOutbreakDto(
                        outbreakId,
                        "powdery_mildew",
                        "Oídio",
                        "fungal",
                        "Palermo",
                        "CABA",
                        3,
                        4,
                        "Tomate",
                        "24 °C, 80 % humedad",
                        now.AddDays(-1),
                        now,
                        now.AddDays(13),
                        ["Regá directo al sustrato sin mojar las hojas."],
                        [new ExposedPlantDto(plantId, "Tomate cherry", true)])
                ]));

        using var client = factory.AuthenticatedClient(userId);
        var response = await client.GetAsync($"/api/outbreaks/active?locationId={locationId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payload = await response.Content.ReadFromJsonAsync<ActiveOutbreakDto[]>();
        Assert.NotNull(payload);
        var item = Assert.Single(payload!);
        Assert.Equal(outbreakId, item.Id);
        Assert.Equal("Oídio", item.ConditionName);
        Assert.Equal(3, item.AffectedUsersCount);
        Assert.Single(item.ExposedPlants);
    }

    [Fact]
    public async Task queDevuelva404SiElDomicilioNoPerteneceAlUsuario()
    {
        using var factory = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var foreignLocationId = Guid.NewGuid();

        factory.OutbreakQuery
            .Setup(s => s.GetActiveForLocationAsync(foreignLocationId, userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ActiveOutbreaksQueryResult(ActiveOutbreaksQueryStatus.LocationNotFound, []));

        using var client = factory.AuthenticatedClient(userId);
        var response = await client.GetAsync($"/api/outbreaks/active?locationId={foreignLocationId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

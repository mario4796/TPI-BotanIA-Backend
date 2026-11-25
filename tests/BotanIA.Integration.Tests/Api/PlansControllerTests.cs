using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Plans.DTOs;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class PlansControllerTests
{
    [Fact]
    public async Task queAlConsultarMiPlanSinSesionRetorneNoAutorizado()
    {
        using var app = new ApiTestFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync("/api/plans/me")).StatusCode);
    }

    [Fact]
    public async Task queAlConsultarMiPlanRetorneCuotasYBeneficiosSegunLaBaseDeDatos()
    {
        using var app = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        var user = new AppUser
        {
            Id = userId,
            Email = "user@botania.test",
            PasswordHash = "h",
            DisplayName = "User",
            PlanTier = "freemium"
        };

        app.AppUsers.Setup(r => r.GetByIdAsync(userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        app.LocationRepository.Setup(r => r.ListByOwnerAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([new Location { Id = Guid.NewGuid(), OwnerUserId = userId, Name = "Casa" }]);
        app.HealthScanUsages.Setup(r => r.CountUserUsageInRangeAsync(userId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(6);
        app.HealthScanUsages.Setup(r => r.CountPlantUsageInRangeAsync(userId, plantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(2);

        using var client = app.AuthenticatedClient(userId);

        var freeResponse = await client.GetAsync($"/api/plans/me?plantId={plantId}");
        Assert.Equal(HttpStatusCode.OK, freeResponse.StatusCode);
        var freeDto = await freeResponse.Content.ReadFromJsonAsync<PlanEntitlementsDto>();
        Assert.NotNull(freeDto);
        Assert.False(freeDto!.IsPremium);
        Assert.Equal(1, freeDto.MaxLocations);
        Assert.Equal(0m, freeDto.StoreDiscountPercent);
        Assert.Equal(14, freeDto.HealthScans.MonthlyRemaining);
        Assert.Equal(2, freeDto.HealthScans.PlantRemaining);

        // Simulamos upgrade sin re-login
        user.PlanTier = "premium";
        var premiumResponse = await client.GetAsync($"/api/plans/me?plantId={plantId}");
        Assert.Equal(HttpStatusCode.OK, premiumResponse.StatusCode);
        var premiumDto = await premiumResponse.Content.ReadFromJsonAsync<PlanEntitlementsDto>();
        Assert.NotNull(premiumDto);
        Assert.True(premiumDto!.IsPremium);
        Assert.Null(premiumDto.MaxLocations);
        Assert.Equal(10m, premiumDto.StoreDiscountPercent);
        Assert.True(premiumDto.HealthScans.IsUnlimited);
    }
}

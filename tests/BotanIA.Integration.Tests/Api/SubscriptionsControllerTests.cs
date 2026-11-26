using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Domain.Constants;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class SubscriptionsControllerTests
{
    [Fact]
    public async Task EndpointsDeSuscripcionSinSesionRetornanUnauthorized()
    {
        using var app = new ApiTestFactory();
        using var client = app.Client();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/subscriptions/checkout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/subscriptions/me")).StatusCode);
    }

    [Fact]
    public async Task EndpointsDeSuscripcionConRolAdminRetornanForbidden()
    {
        using var app = new ApiTestFactory();
        using var adminClient = app.AuthenticatedClient(Guid.NewGuid(), role: "admin", email: "admin@botania.test");

        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.PostAsync("/api/subscriptions/checkout", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await adminClient.GetAsync("/api/subscriptions/me")).StatusCode);
    }

    [Fact]
    public async Task CheckoutDeSuscripcionConUsuarioAutenticadoRetornaPreference()
    {
        using var app = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var subscriptionId = Guid.NewGuid();
        app.Subscriptions
            .Setup(s => s.CreateSubscriptionCheckoutAsync(userId, "user@botania.test", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SubscriptionCheckoutResponse(subscriptionId, "https://mp.test/sub-init"));

        using var client = app.AuthenticatedClient(userId, role: "user", email: "user@botania.test");
        var response = await client.PostAsync("/api/subscriptions/checkout", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<SubscriptionCheckoutResponse>();
        Assert.NotNull(dto);
        Assert.Equal(subscriptionId, dto!.SubscriptionId);
        Assert.Equal("https://mp.test/sub-init", dto.InitPoint);
    }

    [Fact]
    public async Task GetMySubscriptionConUsuarioAutenticadoRetornaEstadoYHistorial()
    {
        using var app = new ApiTestFactory();
        var userId = Guid.NewGuid();
        var expiresAt = new DateTimeOffset(2026, 12, 26, 14, 0, 0, TimeSpan.Zero);
        var expected = new SubscriptionStatusResponse(
            PlanTier: PlanTiers.Premium,
            IsPremium: true,
            PremiumExpiresAt: expiresAt,
            History:
            [
                new SubscriptionHistoryItemDto(
                    Guid.NewGuid(),
                    "premium_monthly",
                    30,
                    8000m,
                    "approved",
                    expiresAt.AddDays(-30),
                    expiresAt,
                    expiresAt.AddDays(-30))
            ]);

        app.Subscriptions
            .Setup(s => s.GetUserSubscriptionStatusAsync(userId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(expected);

        using var client = app.AuthenticatedClient(userId, role: "user", email: "user@botania.test");
        var response = await client.GetAsync("/api/subscriptions/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<SubscriptionStatusResponse>();
        Assert.NotNull(dto);
        Assert.True(dto!.IsPremium);
        Assert.Equal(PlanTiers.Premium, dto.PlanTier);
        Assert.Single(dto.History);
        Assert.Equal("approved", dto.History[0].Status);
    }
}

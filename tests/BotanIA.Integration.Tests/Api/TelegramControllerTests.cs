using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Plans;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class TelegramControllerTests
{
    [Fact]
    public async Task queLosEndpointsPrivadosDeTelegramYPreferenciasExijanSesion()
    {
        using var app = new ApiTestFactory();
        using var anon = app.Client();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync("/api/telegram/link", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.DeleteAsync("/api/telegram/link")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync("/api/telegram/test", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync("/api/users/me/notification-preferences")).StatusCode);
    }

    [Fact]
    public async Task queUsuarioFreemiumRecibaProhibidoAlVincularOProbarTelegramPeroPuedaDesvincular()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.AppUsers.Setup(r => r.GetByIdAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { Id = user, Email = "free@botania.test", PasswordHash = "x", DisplayName = "Free", PlanTier = "freemium" });
        app.Telegram.Setup(s => s.UnlinkAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/telegram/link", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/telegram/test", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/telegram/link")).StatusCode);
        app.Telegram.Verify(s => s.GenerateLinkAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        app.Telegram.Verify(s => s.SendTestMessageAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlGenerarLinkYProbarTelegramInvoqueElServicioYRetorneOk()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var expiresAt = DateTimeOffset.UtcNow.AddMinutes(15);

        app.AppUsers.Setup(r => r.GetByIdAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { Id = user, Email = "pro@botania.test", PasswordHash = "x", DisplayName = "Pro", PlanTier = "premium" });
        app.Telegram.Setup(s => s.GenerateLinkAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramLinkResponseDto("ABCD2345", "Botania_alertas_bot", "https://t.me/Botania_alertas_bot?start=ABCD2345", expiresAt));
        app.Telegram.Setup(s => s.SendTestMessageAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new TelegramTestResponseDto(true, "Mensaje enviado"));
        app.Telegram.Setup(s => s.UnlinkAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        using var client = app.AuthenticatedClient(user);

        var linkRes = await client.PostAsync("/api/telegram/link", null);
        Assert.Equal(HttpStatusCode.OK, linkRes.StatusCode);
        var linkDto = await linkRes.Content.ReadFromJsonAsync<TelegramLinkResponseDto>();
        Assert.Equal("ABCD2345", linkDto!.Code);

        var testRes = await client.PostAsync("/api/telegram/test", null);
        Assert.Equal(HttpStatusCode.OK, testRes.StatusCode);
        var testDto = await testRes.Content.ReadFromJsonAsync<TelegramTestResponseDto>();
        Assert.True(testDto!.Success);

        var unlinkRes = await client.DeleteAsync("/api/telegram/link");
        Assert.Equal(HttpStatusCode.NoContent, unlinkRes.StatusCode);

        app.Telegram.VerifyAll();
    }

    [Fact]
    public async Task queElWebhookValideElHeaderSecretoYProceseUpdatesValidos()
    {
        using var app = new ApiTestFactory(environment: "Production");
        app.Telegram.Setup(s => s.ProcessUpdateAsync(
                It.Is<TelegramUpdate>(u => u.UpdateId == 42),
                It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        using var client = app.Client();
        var payload = new TelegramUpdate { UpdateId = 42 };

        var missingHeader = await client.PostAsJsonAsync("/api/telegram/webhook", payload);
        Assert.Equal(HttpStatusCode.Unauthorized, missingHeader.StatusCode);
        app.Telegram.Verify(s => s.ProcessUpdateAsync(It.IsAny<TelegramUpdate>(), It.IsAny<CancellationToken>()), Times.Never);

        using var invalidRequest = new HttpRequestMessage(HttpMethod.Post, "/api/telegram/webhook")
        {
            Content = JsonContent.Create(payload)
        };
        invalidRequest.Headers.Add("X-Telegram-Bot-Api-Secret-Token", "secreto-incorrecto");
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(invalidRequest)).StatusCode);
        app.Telegram.Verify(s => s.ProcessUpdateAsync(It.IsAny<TelegramUpdate>(), It.IsAny<CancellationToken>()), Times.Never);

        using var validRequest = new HttpRequestMessage(HttpMethod.Post, "/api/telegram/webhook")
        {
            Content = JsonContent.Create(payload)
        };
        validRequest.Headers.Add("X-Telegram-Bot-Api-Secret-Token", "webhook-secret-de-prueba");

        var ok = await client.SendAsync(validRequest);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        app.Telegram.VerifyAll();
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("Staging")]
    public async Task queElWebhookNoProceseUpdatesFueraDeProduccion(string environment)
    {
        using var app = new ApiTestFactory(environment: environment);
        using var client = app.Client();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/telegram/webhook")
        {
            Content = JsonContent.Create(new TelegramUpdate { UpdateId = 42 })
        };
        request.Headers.Add("X-Telegram-Bot-Api-Secret-Token", "webhook-secret-de-prueba");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        app.Telegram.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queElWebhookIgnoreUpdatesFueraDeProduccion()
    {
        using var app = new ApiTestFactory();
        using var client = app.Client();

        var ok = await client.PostAsJsonAsync("/api/telegram/webhook", new TelegramUpdate { UpdateId = 42 });

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        app.Telegram.Verify(s => s.ProcessUpdateAsync(It.IsAny<TelegramUpdate>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlConsultarYGuardarPreferenciasDeNotificacionRetorneEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var dto = new NotificationPreferencesDto(
            true, "fede", true, true, true, "22:00", "08:00", true,
            [new NotificationCategoryPreferenceDto("weather", true, true, true)]);

        app.NotificationPreferences.Setup(s => s.GetMineAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync(dto);
        app.NotificationPreferences.Setup(s => s.UpdateMineAsync(user, It.IsAny<UpdateNotificationPreferencesDto>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(dto);

        using var client = app.AuthenticatedClient(user);

        var getRes = await client.GetAsync("/api/users/me/notification-preferences");
        Assert.Equal(HttpStatusCode.OK, getRes.StatusCode);

        var putRes = await client.PutAsJsonAsync("/api/users/me/notification-preferences",
            new UpdateNotificationPreferencesDto(true, true, true, "22:00", "08:00", true, dto.Categories));
        Assert.Equal(HttpStatusCode.OK, putRes.StatusCode);
        app.NotificationPreferences.VerifyAll();
    }

    [Fact]
    public async Task queAlHabilitarTelegramEnPreferenciasComoFreemiumRetorneProhibido()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.NotificationPreferences.Setup(s => s.UpdateMineAsync(user, It.IsAny<UpdateNotificationPreferencesDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new PremiumFeatureRequiredException(PlanFeatures.Telegram, "Exclusivo Premium"));
        using var client = app.AuthenticatedClient(user);

        var res = await client.PutAsJsonAsync("/api/users/me/notification-preferences",
            new UpdateNotificationPreferencesDto(true, true, true, "22:00", "08:00", true, []));
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }
}

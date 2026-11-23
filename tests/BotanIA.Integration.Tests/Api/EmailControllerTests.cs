using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Email.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class EmailControllerTests
{
    [Fact]
    public async Task queElEndpointDePruebaExijaSesionYRetorneOkAlAutenticarse()
    {
        using var app = new ApiTestFactory();
        using var anon = app.Client();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync("/api/email/test", null)).StatusCode);

        var user = Guid.NewGuid();
        app.EmailNotifications.Setup(s => s.SendTestEmailAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailTestResponseDto(true, "Correo de prueba enviado a ana@botania.app."));

        using var client = app.AuthenticatedClient(user);
        var response = await client.PostAsync("/api/email/test", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var dto = await response.Content.ReadFromJsonAsync<EmailTestResponseDto>();
        Assert.NotNull(dto);
        Assert.True(dto!.Success);
        app.EmailNotifications.VerifyAll();
    }

    [Fact]
    public async Task queElEndpointDePruebaApliqueRateLimitAntiSpamPorUsuario()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.EmailNotifications.Setup(s => s.SendTestEmailAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new EmailTestResponseDto(true, "Correo enviado"));

        using var client = app.AuthenticatedClient(user);

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/api/email/test", null)).StatusCode);
        }

        var throttled = await client.PostAsync("/api/email/test", null);
        Assert.Equal(HttpStatusCode.TooManyRequests, throttled.StatusCode);
    }
}

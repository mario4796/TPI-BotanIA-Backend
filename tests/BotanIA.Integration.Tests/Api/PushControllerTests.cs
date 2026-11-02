using System.Net;
using System.Net.Http.Json;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class PushControllerTests
{
    [Fact]
    public async Task queAlConsultarLaClavePublicaSinSesionRetorneExitoOErrorSiFaltaConfiguracion()
    {
        using var configured = new ApiTestFactory();
        var ok = await configured.Client().GetAsync("/api/push/public-key");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("clave-publica-de-prueba", await ok.Content.ReadAsStringAsync());

        using var missing = new ApiTestFactory("  ");
        Assert.Equal(HttpStatusCode.InternalServerError, (await missing.Client().GetAsync("/api/push/public-key")).StatusCode);
    }

    [Fact]
    public async Task queAlSuscribirseANotificacionesExijaSesionYDatosCompletos()
    {
        using var app = new ApiTestFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().PostAsJsonAsync("/api/push/subscribe", new { endpoint = "https://push.test/1" })).StatusCode);

        using var client = app.AuthenticatedClient(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/push/subscribe", new { endpoint = "https://push.test/1" })).StatusCode);
        app.PushSubscriptions.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlSuscribirseANotificacionesGuardeUnaSuscripcionNueva()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.PushSubscriptions.Setup(r => r.GetByEndpointAsync("https://push.test/1", It.IsAny<CancellationToken>()))
            .ReturnsAsync((PushSubscription?)null);
        app.PushSubscriptions.Setup(r => r.AddAsync(It.Is<PushSubscription>(s => s.UserId == user && s.Endpoint == "https://push.test/1"), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        app.UnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsJsonAsync("/api/push/subscribe", new
        {
            endpoint = "https://push.test/1",
            keys = new { p256dh = "clave", auth = "secreto" }
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        app.PushSubscriptions.VerifyAll();
    }

    [Fact]
    public async Task queAlSuscribirseConUnEndpointExistenteActualiceLaSuscripcionSinDuplicarla()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var existing = new PushSubscription { UserId = Guid.NewGuid(), Endpoint = "https://push.test/1", P256dh = "vieja", Auth = "vieja" };
        app.PushSubscriptions.Setup(r => r.GetByEndpointAsync(existing.Endpoint, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        app.UnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsJsonAsync("/api/push/subscribe", new
        {
            endpoint = existing.Endpoint,
            keys = new { p256dh = "nueva", auth = "nueva" }
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(user, existing.UserId);
        Assert.Equal("nueva", existing.P256dh);
        app.PushSubscriptions.Verify(r => r.AddAsync(It.IsAny<PushSubscription>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task queAlCancelarUnaSuscripcionRetorneSinContenido()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.PushSubscriptions.Setup(r => r.DeleteByEndpointAsync("https://push.test/1", It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        app.UnitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/push/unsubscribe", "https://push.test/1")).StatusCode);
    }

    [Fact]
    public async Task queAlProbarUnaNotificacionInvoqueElServicioYRetorneEstadoCorrecto()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.PushNotifications.Setup(s => s.SendToUserAsync(user, It.IsAny<BotanIA.Application.Notifications.DTOs.PushNotificationMessage>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);
        using var client = app.AuthenticatedClient(user);

        var response = await client.PostAsync("/api/push/test", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        app.PushNotifications.VerifyAll();
    }
}

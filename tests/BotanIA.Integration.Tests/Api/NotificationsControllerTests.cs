using System.Net;
using BotanIA.Application.Notifications.DTOs;
using Moq;

namespace BotanIA.Integration.Tests.Api;

public sealed class NotificationsControllerTests
{
    [Fact]
    public async Task GetMine_Devuelve401SinSesionY200ConSesion()
    {
        using var app = new ApiTestFactory();
        Assert.Equal(HttpStatusCode.Unauthorized, (await app.Client().GetAsync("/api/notifications")).StatusCode);

        var user = Guid.NewGuid();
        app.Notifications.Setup(s => s.GetMineAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using var client = app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/notifications")).StatusCode);
    }

    [Fact]
    public async Task ResolveYRead_Devuelven204O404()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        var found = Guid.NewGuid();
        var missing = Guid.NewGuid();
        app.Notifications.Setup(s => s.ResolveAsync(found, user, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        app.Notifications.Setup(s => s.ResolveAsync(missing, user, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        app.Notifications.Setup(s => s.MarkReadAsync(found, user, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        app.Notifications.Setup(s => s.MarkReadAsync(missing, user, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PatchAsync($"/api/notifications/{found}/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PatchAsync($"/api/notifications/{missing}/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/notifications/{found}/read", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync($"/api/notifications/{missing}/read", null)).StatusCode);
    }

    [Fact]
    public async Task ReadAll_Devuelve204YUsaElUsuarioDeLaSesion()
    {
        using var app = new ApiTestFactory();
        var user = Guid.NewGuid();
        app.Notifications.Setup(s => s.MarkAllReadAsync(user, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/notifications/read-all", null)).StatusCode);
        app.Notifications.VerifyAll();
    }
}
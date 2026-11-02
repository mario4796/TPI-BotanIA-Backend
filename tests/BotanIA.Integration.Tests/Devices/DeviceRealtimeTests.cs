using BotanIA.Api.Hubs;
using BotanIA.Application.Devices;
using BotanIA.Application.Devices.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceRealtimeTests
{
    [Fact]
    public async Task queAlPublicarUnDispositivoEnvieSoloAlPropietarioLosDatosPersistidos()
    {
        var owner = Guid.NewGuid(); var id = Guid.NewGuid();
        var devices = new Mock<IDeviceService>(); var store = new Mock<IDeviceStore>();
        var snapshot = new DeviceDto(id, "esp32-test", "Maceta", null, null, Guid.NewGuid(), null, null, "online", null, -60, []);
        store.Setup(s => s.GetAsync(owner, id, It.IsAny<CancellationToken>())).ReturnsAsync(snapshot);
        using var provider = new ServiceCollection().AddSingleton(devices.Object).AddSingleton(store.Object).BuildServiceProvider();
        var proxy = new Mock<IClientProxy>(); var clients = new Mock<IHubClients>(MockBehavior.Strict);
        clients.Setup(c => c.User(owner.ToString())).Returns(proxy.Object);
        var hub = new Mock<IHubContext<DeviceHub>>(); hub.SetupGet(h => h.Clients).Returns(clients.Object);
        var publisher = new DeviceEventPublisher(hub.Object, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeviceEventPublisher>.Instance);
        await publisher.PublishAsync(new(owner, id, "telemetry", DateTimeOffset.UtcNow), default);
        clients.Verify(c => c.User(owner.ToString()), Times.Once);
        proxy.Verify(p => p.SendCoreAsync("deviceUpdated", It.Is<object?[]>(a => a.Length == 1 &&
            ReferenceEquals(a[0]!.GetType().GetProperty("Device")!.GetValue(a[0]), snapshot)), It.IsAny<CancellationToken>()), Times.Once);
        clients.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlDeshabilitarLaCuentaNoPubliqueActualizaciones()
    {
        var devices = new Mock<IDeviceService>();
        devices.Setup(d => d.EnsureAccessAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.Forbidden, "Cuenta inactiva"));
        using var provider = new ServiceCollection().AddSingleton(devices.Object).BuildServiceProvider();
        var hub = new Mock<IHubContext<DeviceHub>>(MockBehavior.Strict);
        var publisher = new DeviceEventPublisher(hub.Object, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DeviceEventPublisher>.Instance);
        await publisher.PublishAsync(new(Guid.NewGuid(), Guid.NewGuid(), "telemetry", DateTimeOffset.UtcNow), default);
        hub.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(false, "https://frontend.test")]
    [InlineData(true, "https://attacker.test")]
    public async Task queAlConectarAlHubConCuentaInactivaUOrigenAjenoRechaceLaConexion(bool active, string origin)
    {
        var devices = new Mock<IDeviceService>();
        if (!active) devices.Setup(d => d.EnsureAccessAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.Forbidden, "Cuenta inactiva"));
        var http = new DefaultHttpContext(); http.Request.Headers.Origin = origin;
        var features = new FeatureCollection(); features.Set<IHttpContextFeature>(new HttpContextFeature(http));
        var context = new Mock<HubCallerContext>();
        context.SetupGet(c => c.Features).Returns(features);
        context.SetupGet(c => c.UserIdentifier).Returns(Guid.NewGuid().ToString());
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:Origins:0"] = "https://frontend.test" }).Build();
        var hub = new DeviceHub(devices.Object, config) { Context = context.Object };
        await Assert.ThrowsAsync<HubException>(() => hub.OnConnectedAsync());
        context.Verify(c => c.Abort(), Times.Once);
    }

    private sealed class HttpContextFeature(HttpContext context) : IHttpContextFeature
    {
        public HttpContext? HttpContext { get; set; } = context;
    }
}

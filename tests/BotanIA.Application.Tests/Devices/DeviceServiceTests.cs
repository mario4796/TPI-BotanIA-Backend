using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using Moq;

namespace BotanIA.Application.Tests.Devices;

public sealed class DeviceServiceTests
{
    private readonly Guid user = Guid.NewGuid();
    private readonly Mock<IDeviceStore> store = new(MockBehavior.Strict);
    private readonly Mock<IAppUserRepository> users = new();
    private readonly Mock<IDeviceEventPublisher> events = new();
    private DeviceService Service => new(store.Object, users.Object, events.Object, TimeProvider.System);

    public DeviceServiceTests() => users.Setup(r => r.GetByIdAsync(user, It.IsAny<CancellationToken>()))
        .ReturnsAsync(new AppUser { Id = user, PlanTier = "premium" });

    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task AssignmentPreservesSelectedChannel(int channel)
    {
        var device = Guid.NewGuid(); var plant = Guid.NewGuid();
        store.Setup(s => s.AssignAsync(user, device, plant, channel, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        await Service.AssignAsync(user, device, plant, channel, default);
        store.VerifyAll();
        events.Verify(e => e.PublishAsync(It.Is<DeviceEvent>(change => change.Kind == "assignment"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(-1)] [InlineData(4)]
    public async Task InvalidChannelDoesNotMutateAssignments(int channel)
    {
        var error = await Assert.ThrowsAsync<DeviceException>(() => Service.AssignAsync(user, Guid.NewGuid(), Guid.NewGuid(), channel, default));
        Assert.Equal(DeviceError.Invalid, error.Error);
        store.VerifyNoOtherCalls(); events.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("freemium", true)]
    [InlineData("premium", true)]
    public async Task queAlNoTenerAccesoNoConsulteLosDispositivos(string plan, bool disabled)
    {
        users.Setup(r => r.GetByIdAsync(user, It.IsAny<CancellationToken>())).ReturnsAsync(new AppUser {
            Id = user, PlanTier = plan, DisabledAt = disabled ? DateTimeOffset.UtcNow : null });
        var ex = await Assert.ThrowsAsync<DeviceException>(() => Service.ListAsync(user, 0, 50, default));
        Assert.Equal(DeviceError.Forbidden, ex.Error);
        store.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData("freemium")]
    [InlineData("premium")]
    public async Task queAlTenerUnaCuentaActivaPermitaUsarDispositivosSinImportarElPlan(string plan)
    {
        users.Setup(r => r.GetByIdAsync(user, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AppUser { Id = user, PlanTier = plan });
        store.Setup(s => s.ListAsync(user, 0, 50, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        Assert.Empty(await Service.ListAsync(user, 0, 50, default));
        store.VerifyAll();
    }

    [Fact]
    public async Task queAlConsultarUnDispositivoDesconocidoBusquePorPropietarioYRetorneNoEncontrado()
    {
        var device = Guid.NewGuid();
        store.Setup(s => s.GetAsync(user, device, It.IsAny<CancellationToken>())).ReturnsAsync((DeviceDto?)null);
        var ex = await Assert.ThrowsAsync<DeviceException>(() => Service.GetAsync(user, device, default));
        Assert.Equal(DeviceError.NotFound, ex.Error);
    }

    [Theory]
    [InlineData("01")]
    [InlineData("02")]
    public async Task queAlRegistrarUnDispositivoNormaliceSuIdentificador(string number)
    {
        var expected = $"esp32-botania-{number}";
        var request = new RegisterDeviceRequest($" ESP32-BOTANIA-{number} ", "  Maceta  ", Guid.NewGuid(), null);
        store.Setup(s => s.RegisterAsync(user, It.Is<RegisterDeviceRequest>(r => r.Name == "Maceta" && r.ExternalId == expected),
            It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(new DeviceDto(Guid.NewGuid(), expected, "Maceta",
                null, null, request.LocationId, null, null, "provisioning", null, null, []));
        await Service.RegisterAsync(user, request, default);
        store.VerifyAll();
    }
    [Theory]
    [InlineData(-1, 50)]
    [InlineData(0, 0)]
    [InlineData(0, 101)]
    public async Task queAlListarDispositivosConPaginacionInvalidaRechaceLaSolicitud(int offset, int limit)
    {
        await Assert.ThrowsAsync<DeviceException>(() => Service.ListAsync(user, offset, limit, default));
        store.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(32, 200)]
    [InlineData(1, 501)]
    [InlineData(0, 200)]
    public async Task queAlConsultarHistorialConRangoOLimiteInvalidoRechaceLaSolicitud(int days, int limit)
    {
        var now = DateTimeOffset.UtcNow;
        await Assert.ThrowsAsync<DeviceException>(() => Service.HistoryAsync(user, Guid.NewGuid(), null, null,
            now.AddDays(-days), now, null, limit, default));
        store.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlFallarLaAsignacionNoPubliquePorSignalR()
    {
        var device = Guid.NewGuid(); var plant = Guid.NewGuid();
        store.Setup(s => s.AssignAsync(user, device, plant, 0, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.NotFound, "No encontrado"));
        await Assert.ThrowsAsync<DeviceException>(() => Service.AssignAsync(user, device, plant, 0, default));
        events.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlAsignarUnDispositivoPubliqueDespuesDePersistir()
    {
        var device = Guid.NewGuid(); bool saved = false;
        store.Setup(s => s.AssignAsync(user, device, null, 0, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .Callback(() => saved = true).Returns(Task.CompletedTask);
        events.Setup(e => e.PublishAsync(It.IsAny<DeviceEvent>(), It.IsAny<CancellationToken>()))
            .Callback<DeviceEvent, CancellationToken>((change, _) => {
                Assert.True(saved); Assert.Equal(user, change.OwnerUserId); Assert.Equal(device, change.DeviceId);
            }).Returns(Task.CompletedTask);
        await Service.AssignAsync(user, device, null, 0, default);
        events.Verify(e => e.PublishAsync(It.IsAny<DeviceEvent>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task queAlBuscarUnDispositivoIncluyaAlPropietarioParaVerificarSuReactivacion()
    {
        store.Setup(s => s.LookupAsync(user, DeviceIdentity.PrototypeId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceLookupDto(DeviceIdentity.PrototypeId, DeviceIdentity.Model));
        var result = await Service.LookupAsync(user, new DeviceLookupRequest(" ESP32-BOTANIA-01 "), default);
        Assert.Equal(DeviceIdentity.PrototypeId, result.ExternalId);
        store.VerifyAll();
    }
    
    [Fact]
public async Task queAlActualizarUnDispositivoQuiteLosEspaciosDelNombreYPubliqueElCambio()
{
    var device = Guid.NewGuid();
    var locationId = Guid.NewGuid();
    var request = new UpdateDeviceRequest("  Maceta  ", locationId, null);
    store.Setup(s => s.UpdateAsync(
            user,
            device,
            It.Is<UpdateDeviceRequest>(r => r.Name == "Maceta" && r.LocationId == locationId),
            It.IsAny<DateTimeOffset>(),
            It.IsAny<CancellationToken>()))
        .Returns(Task.CompletedTask);
    events.Setup(e => e.PublishAsync(
            It.Is<DeviceEvent>(change => change.OwnerUserId == user && change.DeviceId == device && change.Kind == "updated"),
            It.IsAny<CancellationToken>()))
        .Returns(Task.CompletedTask);

    await Service.UpdateAsync(user, device, request, default);

    store.VerifyAll();
    events.VerifyAll();
}

[Fact]
public async Task queAlDarDeBajaUnDispositivoPubliqueElEventoDeRetiro()
{
    var device = Guid.NewGuid();
    store.Setup(s => s.RetireAsync(user, device, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
        .Returns(Task.CompletedTask);
    events.Setup(e => e.PublishAsync(
            It.Is<DeviceEvent>(change => change.Kind == "retired" && change.DeviceId == device),
            It.IsAny<CancellationToken>()))
        .Returns(Task.CompletedTask);

    await Service.RetireAsync(user, device, default);

    store.VerifyAll();
    events.VerifyAll();
}

[Fact]
public async Task queAlConsultarUnHistorialVacioConRangoValidoRetorneUnaPaginaVacia()
{
    var device = Guid.NewGuid();
    var from = DateTimeOffset.UtcNow.AddDays(-2);
    var to = DateTimeOffset.UtcNow;
    store.Setup(s => s.HistoryAsync(
            user, device, null, null, from, to, null, 200, It.IsAny<CancellationToken>()))
        .ReturnsAsync(new ReadingPage([], null));

    var page = await Service.HistoryAsync(user, device, null, null, from, to, null, 200, default);

    Assert.Empty(page.Items);
    store.VerifyAll();
}

[Fact]
public async Task queAlConsultarHistorialSinDispositivoBusquePorPlanta()
{
    var plantId = Guid.NewGuid();
    var from = DateTimeOffset.UtcNow.AddDays(-1);
    var to = DateTimeOffset.UtcNow;
    store.Setup(s => s.HistoryAsync(
            user, null, plantId, null, from, to, null, 50, It.IsAny<CancellationToken>()))
        .ReturnsAsync(new ReadingPage([], null));

    await Service.HistoryAsync(user, null, plantId, null, from, to, null, 50, default);

    store.VerifyAll();
}
}

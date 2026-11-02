using System.Net;
using System.Net.Http.Json;
using BotanIA.Application.Devices;
using Moq;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceRegistrationApiTests
{
    [Fact]
    public async Task queAlRegistrarUnIdOcupadoDespuesDeLaConsultaRetorneConflicto()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        app.Devices.Setup(s => s.RegisterAsync(user, It.IsAny<RegisterDeviceRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.Conflict, "Este dispositivo ya está registrado."));
        using var client = app.AuthenticatedClient(user);
        var response = await client.PostAsJsonAsync("/api/devices", new {
            externalId = DeviceIdentity.PrototypeId, name = "Otra maceta", locationId = Guid.NewGuid()
        });
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlConsultarUnIdRegistradoInformeSuEstadoSinLanzarExcepcion()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        app.Devices.Setup(s => s.LookupAsync(user, It.IsAny<DeviceLookupRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceLookupDto(DeviceIdentity.PrototypeId, DeviceIdentity.Model, true));
        using var client = app.AuthenticatedClient(user);
        var response = await client.PostAsJsonAsync("/api/devices/lookup", new { externalId = DeviceIdentity.PrototypeId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<DeviceLookupDto>();
        Assert.True(result!.AlreadyRegistered);
        app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlRegistrarUnDispositivoUseSoloElIdentificadorYLaUbicacion()
    {
        using var app = new DeviceApiFactory(); var user = Guid.NewGuid(); var location = Guid.NewGuid(); var id = Guid.NewGuid();
        app.Devices.Setup(s => s.RegisterAsync(user, It.Is<RegisterDeviceRequest>(r => r.ExternalId == DeviceIdentity.PrototypeId &&
            r.LocationId == location && r.Name == "Maceta"), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceDto(id, DeviceIdentity.PrototypeId, "Maceta", null, null, location, null, null, "provisioning", null, null, []));
        using var client = app.AuthenticatedClient(user);
        var response = await client.PostAsJsonAsync("/api/devices", new { externalId = DeviceIdentity.PrototypeId, name = "Maceta", locationId = location });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode); app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlConsultarUnDispositivoAcepteElTextoDelQr()
    {
        using var app = new DeviceApiFactory(); var user = Guid.NewGuid();
        app.Devices.Setup(s => s.LookupAsync(user, It.Is<DeviceLookupRequest>(r => r.ExternalId == DeviceIdentity.PrototypeId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DeviceLookupDto(DeviceIdentity.PrototypeId, DeviceIdentity.Model));
        using var client = app.AuthenticatedClient(user);
        var response = await client.PostAsJsonAsync("/api/devices/lookup", new { externalId = DeviceIdentity.PrototypeId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlRegistrarUnDispositivoExijaUnaSesion()
    {
        using var app = new DeviceApiFactory(); using var client = app.CreateClient();
        var response = await client.PostAsJsonAsync("/api/devices", new { externalId = DeviceIdentity.PrototypeId, name = "Maceta", locationId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode); app.Devices.VerifyNoOtherCalls();
    }
}

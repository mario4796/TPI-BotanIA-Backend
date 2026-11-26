using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using BotanIA.Application.Devices;
using BotanIA.Application.Devices.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Workers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Moq;

namespace BotanIA.Integration.Tests.Devices;

public sealed class DeviceApiTests
{
    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)]
    public async Task AssignmentPassesTheRequestedPositionToTheService(int channel)
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid(); var id = Guid.NewGuid(); var plantId = Guid.NewGuid();
        app.Devices.Setup(d => d.AssignAsync(user, id, plantId, channel, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var client = app.AuthenticatedClient(user);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/devices/{id}/plant", new { plantId, channel })).StatusCode);
        app.Devices.VerifyAll();
    }

    [Theory]
    [InlineData(-1)] [InlineData(4)]
    public async Task AssignmentRejectsOutOfRangePositions(int channel)
    {
        using var app = new DeviceApiFactory(); using var client = app.AuthenticatedClient(Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"/api/devices/{Guid.NewGuid()}/plant", new { plantId = Guid.NewGuid(), channel })).StatusCode);
        app.Devices.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PlacementValidationIsReturnedAsAnActionableError()
    {
        using var app = new DeviceApiFactory(); var user = Guid.NewGuid(); var id = Guid.NewGuid();
        app.Devices.Setup(d => d.AssignAsync(user, id, It.IsAny<Guid?>(), 0, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(DeviceError.Invalid, "Elegí una planta del domicilio del dispositivo."));
        using var client = app.AuthenticatedClient(user);
        var response = await client.PutAsJsonAsync($"/api/devices/{id}/plant", new { plantId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Elegí una planta", await response.Content.ReadAsStringAsync());
    }
    [Theory]
    [InlineData("/api/devices")]
    [InlineData("/api/devices/11111111-1111-1111-1111-111111111111")]
    [InlineData("/hubs/devices/negotiate?negotiateVersion=1")]
    public async Task queAlConsultarDispositivosSinAutenticacionRetorneNoAutorizado(string path)
    {
        using var app = new DeviceApiFactory();
        using var client = app.CreateClient();
        var response = path.Contains("negotiate") ? await client.PostAsync(path, null) : await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        app.Devices.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task queAlAutenticarseConCookiePaseLaIdentidadALaAplicacion()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        app.Devices.Setup(d => d.ListAsync(user, 0, 50, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        using var client = app.AuthenticatedClient(user);
        var response = await client.GetAsync("/api/devices");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlRecibirUnaIdentidadDeUsuarioInvalidaRetorneNoAutorizado()
    {
        using var app = new DeviceApiFactory();
        using var client = app.AuthenticatedClient(Guid.Empty);
        var response = await client.GetAsync("/api/devices");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        app.Devices.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(DeviceError.Forbidden, HttpStatusCode.Forbidden)]
    [InlineData(DeviceError.NotFound, HttpStatusCode.NotFound)]
    public async Task queAlOcurrirUnErrorDeAplicacionRetorneProblemDetails(DeviceError error, HttpStatusCode expected)
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid(); var device = Guid.NewGuid();
        app.Devices.Setup(d => d.GetAsync(user, device, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DeviceException(error, "No disponible"));
        using var client = app.AuthenticatedClient(user);
        var response = await client.GetAsync($"/api/devices/{device}");
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
    [Fact]
    public async Task queAlActualizarUnDispositivoRetorneSinContenido()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        var locationId = Guid.NewGuid();
        app.Devices.Setup(d => d.UpdateAsync(user, id, It.Is<UpdateDeviceRequest>(r => r.Name == "Maceta" && r.LocationId == locationId), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        using var client = app.AuthenticatedClient(user);

        var response = await client.PutAsJsonAsync($"/api/devices/{id}", new { name = "Maceta", locationId });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlAsignarOLiberarLaPlantaRetorneSinContenido()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        app.Devices.Setup(d => d.AssignAsync(user, id, plantId, 0, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        app.Devices.Setup(d => d.AssignAsync(user, id, null, 0, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/devices/{id}/plant", new { plantId })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync($"/api/devices/{id}/plant", new { plantId = (Guid?)null })).StatusCode);
    }

    [Fact]
    public async Task queAlDarDeBajaUnDispositivoRetorneSinContenido()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        var id = Guid.NewGuid();
        app.Devices.Setup(d => d.RetireAsync(user, id, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        using var client = app.AuthenticatedClient(user);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/devices/{id}")).StatusCode);
        app.Devices.VerifyAll();
    }

    [Fact]
    public async Task queAlConsultarLecturasDevuelvaLaPaginaDelDispositivoODeLaPlanta()
    {
        using var app = new DeviceApiFactory();
        var user = Guid.NewGuid();
        var deviceId = Guid.NewGuid();
        var plantId = Guid.NewGuid();
        app.Devices.Setup(d => d.HistoryAsync(user, deviceId, null, null, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), null, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReadingPage([], null));
        app.Devices.Setup(d => d.HistoryAsync(user, null, plantId, null, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), null, 200, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ReadingPage([], null));
        using var client = app.AuthenticatedClient(user);
        var range = "from=2026-01-01T00:00:00Z&to=2026-01-02T00:00:00Z";

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/devices/{deviceId}/readings?{range}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/plants/{plantId}/sensor-readings?{range}")).StatusCode);
        app.Devices.VerifyAll();
    }
}

internal sealed class DeviceApiFactory : WebApplicationFactory<Program>
{
    private const string Key = "botania-tests-only-key-not-for-production-1234567890";
    public Mock<IDeviceSettings> Settings { get; } = new(MockBehavior.Strict);
    public Mock<IDeviceWatering> Watering { get; } = new(MockBehavior.Strict);
    public Mock<IDeviceService> Devices { get; } = new(MockBehavior.Strict);
    public Mock<IAppUserRepository> AppUsers { get; } = new();
    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["ConnectionStrings:BotanIA"] = "Host=127.0.0.1;Database=unused;Username=unused;Password=unused",
            ["JwtSettings:SecretKey"] = Key, ["JwtSettings:Issuer"] = "botania-tests", ["JwtSettings:Audience"] = "botania-tests"
        }));
        return base.CreateHost(builder);
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["ConnectionStrings:BotanIA"] = "Host=127.0.0.1;Database=unused;Username=unused;Password=unused",
            ["JwtSettings:SecretKey"] = Key, ["JwtSettings:Issuer"] = "botania-tests", ["JwtSettings:Audience"] = "botania-tests",
            ["Mqtt:Enabled"] = "false", ["Cors:Origins:0"] = "https://frontend.test"
        }));
        builder.ConfigureTestServices(services => {
            foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService) &&
                (d.ImplementationType == typeof(MqttDeviceWorker) || d.ImplementationType == typeof(DeviceConnectivityWorker)
                    || d.ImplementationType == typeof(NotificationWorker))).ToList()) services.Remove(descriptor);
            AppUsers.Setup(r => r.IsEnabledAsync(It.Is<Guid>(id => id != Guid.Empty), It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);
            services.RemoveAll<IAppUserRepository>(); services.AddSingleton(AppUsers.Object);
            services.RemoveAll<IDeviceService>(); services.AddSingleton(Devices.Object);
            services.RemoveAll<IDeviceSettings>(); services.AddSingleton(Settings.Object);
            services.RemoveAll<IDeviceWatering>(); services.AddSingleton(Watering.Object);
        });
    }
    public HttpClient AuthenticatedClient(Guid user)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        var token = new JwtSecurityToken("botania-tests", "botania-tests", [new Claim("sub", user.ToString())],
            expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Add("Cookie", "botania.auth=" + new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }
}

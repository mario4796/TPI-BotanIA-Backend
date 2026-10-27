using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using BotanIA.Application.Devices;
using BotanIA.Application.Devices.Interfaces;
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
    [InlineData("/api/devices")]
    [InlineData("/api/devices/11111111-1111-1111-1111-111111111111")]
    [InlineData("/hubs/devices/negotiate?negotiateVersion=1")]
    public async Task Anonymous_IsUnauthorized(string path)
    {
        using var app = new DeviceApiFactory();
        using var client = app.CreateClient();
        var response = path.Contains("negotiate") ? await client.PostAsync(path, null) : await client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        app.Devices.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CookieIdentity_IsPassedToApplication()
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
    public async Task InvalidUserIdentity_IsUnauthorized()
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
    public async Task ApplicationErrors_AreProblemDetails(DeviceError error, HttpStatusCode expected)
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
}

internal sealed class DeviceApiFactory : WebApplicationFactory<Program>
{
    private const string Key = "botania-tests-only-key-not-for-production-1234567890";
    public Mock<IDeviceService> Devices { get; } = new(MockBehavior.Strict);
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
            services.RemoveAll<IDeviceService>(); services.AddSingleton(Devices.Object);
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

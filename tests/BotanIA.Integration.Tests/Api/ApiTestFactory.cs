using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using BotanIA.Application.Auth.Interfaces;
using BotanIA.Application.Climate.Interfaces;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Nurseries;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Telegram;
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

namespace BotanIA.Integration.Tests.Api;

public sealed class ApiTestFactory : WebApplicationFactory<Program>
{
    private const string Key = "botania-tests-only-key-not-for-production-1234567890";

    public ApiTestFactory(
        string vapidPublicKey = "clave-publica-de-prueba",
        string environment = "Testing",
        string? webRootPath = null)
    {
        VapidPublicKey = vapidPublicKey;
        EnvironmentName = environment;
        WebRootPath = webRootPath;
    }

    public string VapidPublicKey { get; }
    private string EnvironmentName { get; }
    private string? WebRootPath { get; }
    public Mock<IAuthService> Auth { get; } = new(MockBehavior.Strict);
    public Mock<IAppUserRepository> AppUsers { get; } = new();
    public Mock<IUserService> Users { get; } = new(MockBehavior.Strict);
    public Mock<ILocationService> Locations { get; } = new(MockBehavior.Strict);
    public Mock<ILocationAreaService> Areas { get; } = new(MockBehavior.Strict);
    public Mock<ILocationRepository> LocationRepository { get; } = new(MockBehavior.Strict);
    public Mock<IPlantCatalogQueryService> PlantCatalog { get; } = new(MockBehavior.Strict);
    public Mock<IPlantTimelineService> PlantTimeline { get; } = new(MockBehavior.Strict);
    public Mock<IPlantLifecycleService> PlantLifecycle { get; } = new(MockBehavior.Strict);
    public Mock<ISeedlingLifecycleService> Seedlings { get; } = new(MockBehavior.Strict);
    public Mock<IPlantCareTaskService> PlantCare { get; } = new(MockBehavior.Strict);
    public Mock<IPlantDiagnosisService> PlantDiagnosis { get; } = new(MockBehavior.Strict);
    public Mock<IHealthScanUsageRepository> HealthScanUsages { get; } = new();
    public Mock<IEvaluationFeedbackService> EvaluationFeedback { get; } = new(MockBehavior.Strict);
    public Mock<IOutbreakQueryService> OutbreakQuery { get; } = new(MockBehavior.Strict);
    public Mock<IPlantPhotoService> PlantPhotos { get; } = new(MockBehavior.Strict);
    public Mock<IPlantCompatibilityService> Compatibility { get; } = new(MockBehavior.Strict);
    public Mock<IPlantImageNormalizer> ImageNormalizer { get; } = new(MockBehavior.Strict);
    public Mock<IPlantPhotoStorage> PhotoStorage { get; } = new(MockBehavior.Strict);
    public Mock<INotificationService> Notifications { get; } = new(MockBehavior.Strict);
    public Mock<INotificationPreferencesService> NotificationPreferences { get; } = new(MockBehavior.Strict);
    public Mock<IEmailSender> EmailSender { get; } = new(MockBehavior.Strict);
    public Mock<IEmailNotificationService> EmailNotifications { get; } = new(MockBehavior.Strict);
    public Mock<ITelegramService> Telegram { get; } = new(MockBehavior.Strict);
    public Mock<IPushSubscriptionRepository> PushSubscriptions { get; } = new(MockBehavior.Strict);
    public Mock<IPushNotificationService> PushNotifications { get; } = new(MockBehavior.Strict);
    public Mock<IUnitOfWork> UnitOfWork { get; } = new(MockBehavior.Strict);
    public Mock<IWeatherService> Weather { get; } = new(MockBehavior.Strict);
    public Mock<IPlantClimateImpactService> ClimateImpacts { get; } = new(MockBehavior.Strict);
    public Mock<IGeographyProvider> Geography { get; } = new(MockBehavior.Strict);
    public Mock<INurseriesService> Nurseries { get; } = new(MockBehavior.Strict);
    public Mock<ISubscriptionService> Subscriptions { get; } = new(MockBehavior.Strict);

    public HttpClient Client() =>
        CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    public HttpClient AuthenticatedClient(Guid user, string? role = null, string? email = null)
    {
        var client = Client();
        var claims = new List<Claim> { new("sub", user.ToString()) };
        if (!string.IsNullOrWhiteSpace(role))
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }
        if (!string.IsNullOrWhiteSpace(email))
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Email, email));
        }

        var token = new JwtSecurityToken(
            "botania-tests",
            "botania-tests",
            claims,
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)),
                SecurityAlgorithms.HmacSha256));
        client.DefaultRequestHeaders.Add("Cookie", "botania.auth=" + new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(Settings()));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        if (WebRootPath is not null)
        {
            builder.UseWebRoot(WebRootPath);
        }
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(Settings()));
        builder.ConfigureTestServices(services =>
        {
            foreach (var descriptor in services.Where(d => d.ServiceType == typeof(IHostedService) &&
                (d.ImplementationType == typeof(MqttDeviceWorker)
                    || d.ImplementationType == typeof(DeviceConnectivityWorker)
                    || d.ImplementationType == typeof(NotificationWorker)
                    || d.ImplementationType == typeof(TelegramPollingWorker))).ToList())
            {
                services.Remove(descriptor);
            }

            AppUsers.Setup(r => r.IsEnabledAsync(It.Is<Guid>(id => id != Guid.Empty), It.IsAny<CancellationToken>()))
                .ReturnsAsync(true);

            Replace(services, Auth);
            Replace(services, AppUsers);
            Replace(services, Users);
            Replace(services, Locations);
            Replace(services, Areas);
            Replace(services, LocationRepository);
            Replace(services, PlantCatalog);
            Replace(services, PlantTimeline);
            Replace(services, PlantLifecycle);
            Replace(services, Seedlings);
            Replace(services, PlantCare);
            Replace(services, PlantDiagnosis);
            Replace(services, HealthScanUsages);
            Replace(services, EvaluationFeedback);
            Replace(services, OutbreakQuery);
            Replace(services, PlantPhotos);
            Replace(services, Compatibility);
            Replace(services, ImageNormalizer);
            Replace(services, PhotoStorage);
            Replace(services, Notifications);
            Replace(services, NotificationPreferences);
            Replace(services, EmailSender);
            Replace(services, EmailNotifications);
            Replace(services, Telegram);
            Replace(services, PushSubscriptions);
            Replace(services, PushNotifications);
            Replace(services, UnitOfWork);
            Replace(services, Weather);
            Replace(services, ClimateImpacts);
            Replace(services, Geography);
            Replace(services, Nurseries);
            Replace(services, Subscriptions);
        });
    }

    private Dictionary<string, string?> Settings() => new()
    {
        ["ConnectionStrings:BotanIA"] = "Host=127.0.0.1;Database=unused;Username=unused;Password=unused",
        ["JwtSettings:SecretKey"] = Key,
        ["JwtSettings:Issuer"] = "botania-tests",
        ["JwtSettings:Audience"] = "botania-tests",
        ["Mqtt:Enabled"] = "false",
        ["Cors:Origins:0"] = "https://frontend.test",
        ["Vapid:PublicKey"] = VapidPublicKey,
        ["Vapid:PrivateKey"] = "clave-privada-de-prueba",
        ["Telegram:Enabled"] = "true",
        ["Telegram:BotToken"] = "12345:token-de-prueba",
        ["Telegram:BotUsername"] = "Botania_alertas_bot",
        ["Telegram:WebhookSecret"] = "webhook-secret-de-prueba",
        ["Telegram:UsePolling"] = "false",
        ["Email:Enabled"] = "false",
        ["Email:RequireHttpsLinks"] = "false"
    };

    private static void Replace<T>(IServiceCollection services, Mock<T> mock) where T : class
    {
        services.RemoveAll<T>();
        services.AddSingleton(mock.Object);
    }
}

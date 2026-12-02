using BotanIA.Application.ApiUsage.Interfaces;
using BotanIA.Application.Auth;
using BotanIA.Application.Climate;
using BotanIA.Application.Devices;
using BotanIA.Application.Email;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Guidance;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interests;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Nurseries;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Plants;
using BotanIA.Application.Products;
using BotanIA.Application.SensorReadings;
using BotanIA.Application.Store;
using BotanIA.Application.Store.Interfaces;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.Interfaces;
using BotanIA.Application.TravelMode.Interfaces;
using BotanIA.Application.Users;
using BotanIA.Infrastructure.Authentication;
using BotanIA.Infrastructure.Climate;
using BotanIA.Infrastructure.Devices;
using BotanIA.Infrastructure.Email;
using BotanIA.Infrastructure.Geography;
using BotanIA.Infrastructure.Notifications;
using BotanIA.Infrastructure.Nurseries;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.PlantAnalysis;
using BotanIA.Infrastructure.Plants;
using BotanIA.Infrastructure.Repositories;
using BotanIA.Infrastructure.Repositories.ApiUsage;
using BotanIA.Infrastructure.Repositories.Auth;
using BotanIA.Infrastructure.Repositories.Guidance;
using BotanIA.Infrastructure.Repositories.Interests;
using BotanIA.Infrastructure.Repositories.Notifications;
using BotanIA.Infrastructure.Repositories.Nurseries;
using BotanIA.Infrastructure.Repositories.Plans;
using BotanIA.Infrastructure.Repositories.Store;
using BotanIA.Infrastructure.Storage;
using BotanIA.Infrastructure.Store;
using BotanIA.Infrastructure.Telegram;
using BotanIA.Infrastructure.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Net.Http.Headers;

namespace BotanIA.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        OpenWeatherOptions openWeatherOptions,
        string plantPhotoStoragePath)
    {
        services.AddDbContext<BotanIADbContext>(options =>
            options.UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());
        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<DeviceLiveTelemetry>();
        services.AddScoped<DeviceConfigurationStore>();
        services.AddSingleton<MqttDeviceSettings>();
        services.AddSingleton<IDeviceSettings>(provider => provider.GetRequiredService<MqttDeviceSettings>());
        services.AddSingleton<IDeviceNames>(provider => provider.GetRequiredService<MqttDeviceSettings>());
        services.AddSingleton<IDeviceWatering>(provider => provider.GetRequiredService<MqttDeviceSettings>());
        services.AddScoped<DeviceNameSynchronizer>();
        services.AddScoped<IDeviceStore, DeviceStore>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddHostedService<MqttDeviceWorker>();
        services.AddHostedService<LocalMqttTimeServer>();
        services.AddHostedService<DeviceConnectivityWorker>();
        services.AddHostedService<DeviceNameSyncWorker>();
        services.AddScoped<ICheckoutService, CheckoutService>();
        services.AddScoped<IShippingService, ShippingService>();
        services.AddScoped<ISubscriptionService, SubscriptionService>();
        services.AddScoped<IPlanSubscriptionRepository, PlanSubscriptionRepository>();

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<BotanIADbContext>());
        services.AddScoped<IAppUserRepository, AppUserRepository>();
        services.AddScoped<IPasswordResetTokenRepository, PasswordResetTokenRepository>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<ILocationAreaRepository, LocationAreaRepository>();
        services.AddScoped<ILocationAreaService, LocationAreaService>();
        services.AddScoped<ISpeciesRepository, SpeciesRepository>();
        services.AddScoped<IPlantRepository, PlantRepository>();
        services.AddScoped<IPlantReadRepository, PlantReadRepository>();
        services.AddScoped<IPlantTimelineRepository, PlantTimelineRepository>();
        services.AddSingleton<IPlantTimelinePdfExporter, QuestPdfPlantTimelineExporter>();
        services.AddScoped<IPlantEvaluationContextRepository, PlantEvaluationContextRepository>();
        services.AddScoped<IInterestRepository, InterestRepository>();
        services.AddScoped<IInterestService, InterestService>();
        services.AddScoped<IPlantPhotoRepository, PlantPhotoRepository>();
        services.AddScoped<IPlantPhotoStorage, CloudinaryPhotoStorage>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddSingleton<IPlantImageNormalizer, PlantImageNormalizer>();
        services.AddScoped<ICareEventRepository, CareEventRepository>();
        services.AddScoped<IPlantTaskRepository, PlantTaskRepository>();
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<IDeviceSensorRepository, DeviceSensorRepository>();
        services.AddScoped<IDevicePlantAssignmentRepository, DevicePlantAssignmentRepository>();
        services.AddScoped<IDeviceCommandRepository, DeviceCommandRepository>();
        services.AddScoped<IDeviceCommandEventRepository, DeviceCommandEventRepository>();
        services.AddScoped<ISensorReadingRepository, SensorReadingRepository>();
        services.AddScoped<IPlantCompatibilityRepository, PlantCompatibilityRepository>();
        services.AddScoped<INotificationPreferencesRepository, NotificationPreferencesRepository>();
        services.AddScoped<INotificationPreferencesService, NotificationPreferencesService>();
        services.AddScoped<IPushSubscriptionRepository, PushSubscriptionRepository>();
        services.AddScoped<IPushNotificationService, WebPushNotificationService>();
        services.AddScoped<INotificationDispatcher, NotificationDispatcher>();
        services.AddScoped<IEmailNotificationService, EmailNotificationService>();
        services.AddScoped<ITelegramService, TelegramService>();
        services.AddHttpClient<ITelegramBotClient, TelegramBotClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(35);
        });
        services.AddHttpClient<IEmailSender, ResendEmailSender>((serviceProvider, client) =>
        {
            var emailOptions = serviceProvider.GetRequiredService<IOptions<EmailOptions>>().Value;
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(emailOptions.TimeoutSeconds, 1, 60));
        });
        services.AddScoped<INurseryRepository, NurseryRepository>();
        services.AddHostedService<NotificationWorker>();
        services.AddHostedService<TelegramPollingWorker>();
        services.AddScoped<IApiUsageRepository, ApiUsageRepository>();
        services.AddScoped<ITravelModeRepository, TravelModeRepository>();
        services.AddScoped<IMercadoPagoGateway, MercadoPagoGateway>();
        services.AddScoped<IMercadoPagoWebhookValidator, MercadoPagoWebhookValidator>();
        services.AddScoped<IProductRepository, ProductRepository>();
        services.AddScoped<IProductService, ProductService>();
        services.AddScoped<IOrderRepository, OrderRepository>();

        services.AddScoped<IJwtGenerator, JwtGenerator>();

        services.AddHttpClient<IPlantImageAnalyzer, LmStudioPlantImageAnalyzer>(LmStudioOptions.PrimaryClientName, (serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<LmStudioOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            SetLmStudioAuthorization(client, options.ApiKey ?? options.ApiToken);
        });

        services.AddHttpClient(LmStudioOptions.LocalClientName, (serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<LmStudioOptions>>().Value;
            client.BaseAddress = new Uri(options.LocalBaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            var sameServer = Uri.Compare(
                client.BaseAddress,
                new Uri(options.BaseUrl),
                UriComponents.SchemeAndServer,
                UriFormat.Unescaped,
                StringComparison.OrdinalIgnoreCase) == 0;
            SetLmStudioAuthorization(client, options.LocalApiKey ?? (sameServer ? options.ApiKey ?? options.ApiToken : null));
        });

        services.AddHttpClient<IPlantSpeciesIdentifier, PlantNetPlantSpeciesIdentifier>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<PlantNetOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 1, 60));
        });

        services.AddScoped<ISpeciesResolver, DatabaseSpeciesResolver>();

        services.AddScoped<IAiRunRepository, AiRunRepository>();
        services.AddScoped<IEvaluationFeedbackRepository, EvaluationFeedbackRepository>();
        services.AddScoped<IHealthAssessmentRepository, HealthAssessmentRepository>();
        services.AddScoped<IHealthScanUsageRepository, HealthScanUsageRepository>();
        services.AddScoped<IOutbreakRepository, OutbreakRepository>();
        services.AddScoped<IRecommendationRepository, RecommendationRepository>();

        services.AddSingleton(openWeatherOptions);
        services.AddSingleton<GooglePlacesResponseCache>();
        services.AddHttpClient<INurseryPlacesProvider, GooglePlacesClient>((serviceProvider, client) =>
        {
            var options = serviceProvider.GetRequiredService<IOptions<GooglePlacesOptions>>().Value;
            client.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 1, 60));
        });
        services.AddHttpClient<IWeatherProvider, OpenWeatherClient>(client =>
        {
            client.BaseAddress = new Uri(openWeatherOptions.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(openWeatherOptions.TimeoutSeconds, 1, 60));
        });

        services.AddHttpClient<IGeographyProvider, GeorefClient>(client =>
        {
            client.BaseAddress = new Uri("https://apis.datos.gob.ar/georef/api/v2.0/");
            client.Timeout = TimeSpan.FromSeconds(15);
        });

        services.AddHttpClient("ShippingGeocoder", client =>
        {
            client.BaseAddress = new Uri("https://nominatim.openstreetmap.org/");
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BotanIA/1.0 (contacto@botania.com)");
        });

        services.AddHttpClient("ShippingRouter", client =>
        {
            client.BaseAddress = new Uri("https://router.project-osrm.org/");
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("BotanIA/1.0 (contacto@botania.com)");
        });

        return services;
    }

    private static void SetLmStudioAuthorization(HttpClient client, string? apiKey)
    {
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        }
    }
}

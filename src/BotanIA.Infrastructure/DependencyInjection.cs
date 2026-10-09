using BotanIA.Application.Devices;
using BotanIA.Application.Climate;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Locations;
using BotanIA.Application.Plants;
using BotanIA.Application.SensorReadings;
using BotanIA.Application.Users;
using BotanIA.Infrastructure.Persistence;
using BotanIA.Infrastructure.Repositories;
using BotanIA.Infrastructure.Climate;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BotanIA.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString,
        OpenWeatherOptions openWeatherOptions)
    {
        services.AddDbContext<BotanIADbContext>(options =>
            options.UseNpgsql(connectionString)
                .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<BotanIADbContext>());
        services.AddScoped<IAppUserRepository, AppUserRepository>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<ISpeciesRepository, SpeciesRepository>();
        services.AddScoped<IPlantRepository, PlantRepository>();
        services.AddScoped<IPlantPhotoRepository, PlantPhotoRepository>();
        services.AddScoped<IDeviceRepository, DeviceRepository>();
        services.AddScoped<ISensorReadingRepository, SensorReadingRepository>();

        services.AddSingleton(openWeatherOptions);
        services.AddHttpClient<IWeatherProvider, OpenWeatherClient>(client =>
        {
            client.BaseAddress = new Uri(openWeatherOptions.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(openWeatherOptions.TimeoutSeconds, 1, 60));
        });

        return services;
    }
}

using Microsoft.Extensions.Hosting;
using BotanIA.Application.Climate;
using BotanIA.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BotanIA.Infrastructure.Persistence;

namespace BotanIA.Infrastructure.Workers;

public class NotificationWorker : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<NotificationWorker> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(30);

    public NotificationWorker(IServiceProvider serviceProvider, ILogger<NotificationWorker> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("NotificationWorker iniciado.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _serviceProvider.CreateScope();
                // Obtenemos el DbContext del scope local
                var db = scope.ServiceProvider.GetRequiredService<BotanIADbContext>();
                var weatherService = scope.ServiceProvider.GetRequiredService<IWeatherService>();

                var now = DateTimeOffset.UtcNow;

                // Le pasamos el 'db' local a los métodos
                await GenerateRecurringTasksAsync(db, stoppingToken);
                await ProcessWateringTasksAsync(db, now, stoppingToken);
                await ProcessClimateRisksAsync(db, weatherService, stoppingToken);

                await db.SaveChangesAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error al procesar notificaciones automáticas.");
            }

            await Task.Delay(_checkInterval, stoppingToken);
        }
    }

    private async Task GenerateRecurringTasksAsync(BotanIADbContext db, CancellationToken stoppingToken)
    {
        var now = DateTimeOffset.UtcNow;

        // Solo traemos los IDs de las plantas/semillas activas
        var plantIds = await db.Plants
            .Where(p => p.ArchivedAt == null)
            .Select(p => p.Id)
            .ToListAsync(stoppingToken);

        foreach (var plantId in plantIds)
        {
            var hasPendingTask = await db.PlantTasks
                .AnyAsync(t => t.PlantId == plantId && t.ActionType == "water" && t.Status == "pending", stoppingToken);

            if (!hasPendingTask)
            {
                var lastCompleted = await db.PlantTasks
                    .Where(t => t.PlantId == plantId && t.ActionType == "water" && t.Status == "completed")
                    .OrderByDescending(t => t.CompletedAt)
                    .FirstOrDefaultAsync(stoppingToken);

                // Hardcodeamos la frecuencia a 24 horas
                var frequencyHours = 24;
                var nextDueDate = lastCompleted?.CompletedAt?.AddHours(frequencyHours) ?? now.AddHours(2);

                var newTask = new PlantTask
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    ActionType = "water",
                    Title = "Confirmar humedad",
                    Instructions = "Verificá que el sustrato no esté seco.",
                    Status = "pending",
                    DueAt = nextDueDate,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                db.PlantTasks.Add(newTask);
            }
        }
    }
    private async Task ProcessWateringTasksAsync(BotanIADbContext db, DateTimeOffset now, CancellationToken stoppingToken)
    {
        var pendingTasksWithUsers = await (
            from task in db.PlantTasks
            where task.ActionType == "water" && task.Status == "pending" && task.DueAt != null
            join plant in db.Plants on task.PlantId equals plant.Id
            where plant.ArchivedAt == null
            select new
            {
                Task = task,
                OwnerUserId = plant.OwnerUserId
            }
        ).ToListAsync(stoppingToken);

        foreach (var item in pendingTasksWithUsers)
        {
            var task = item.Task;
            var ownerId = item.OwnerUserId;
            var hoursUntilDue = (task.DueAt!.Value - now).TotalHours;

            if (hoursUntilDue <= 0)
            {
                await UpsertNotificationAsync(db, ownerId, "urgent",
                    "¡Riego atrasado!", "La planta necesita agua urgente.", "water_drop",
                    "plant", task.PlantId, "task", task.Id);
            }
            else if (hoursUntilDue <= 5)
            {
                await UpsertNotificationAsync(db, ownerId, "normal",
                    "Riego programado", "Hoy te toca regar esta planta.", "water_drop",
                    "plant", task.PlantId, "task", task.Id);
            }
        }
    }

    private async Task ProcessClimateRisksAsync(BotanIADbContext db, IWeatherService weatherService, CancellationToken stoppingToken)
    {
        var plantsToCheck = await db.Plants
            .Where(p => (p.Environment == "outdoor" || p.Environment == "covered")
                     && p.LifecycleStage != "seed"
                     && p.ArchivedAt == null)
            .ToListAsync(stoppingToken);

        foreach (var plant in plantsToCheck)
        {
            try
            {
                var weatherData = await weatherService.GetByLocationIdAsync(plant.LocationId, stoppingToken);
                if (weatherData?.Current == null) continue;

                var observedRain = await ReconcileRainForecastsAsync(
                    db,
                    plant,
                    weatherData,
                    DateTimeOffset.UtcNow,
                    stoppingToken);
                var alreadyNotifiedRain = observedRain || await db.Notifications.AnyAsync(
                    notification => notification.TargetId == plant.Id
                        && notification.SourceType == "weather"
                        && notification.ExpectedAt == null
                        && notification.ResolvedAt == null
                        && notification.Title == "¡Está lloviendo!",
                    stoppingToken);

                decimal temp = weatherData.Current.TemperatureCelsius;

                decimal wind = weatherData.Current.WindSpeedKmh;
                var risk = EvaluateClimateRisk(plant.Environment!, plant.LifecycleStage, temp, wind);

                if (risk is not null && (risk.Title != "¡Está lloviendo!" || !alreadyNotifiedRain))
                {
                    await UpsertNotificationAsync(db, plant.OwnerUserId, risk.Priority,
                        risk.Title, risk.Body, risk.Icon,
                        "plant", plant.Id, "weather", plant.Id);
                }

                if (IsObservedRain(weatherData.Current) && !alreadyNotifiedRain)
                {
                    await UpsertNotificationAsync(db, plant.OwnerUserId, "urgent",
                        "¡Está lloviendo!", "Se registró lluvia. Revisá el drenaje y protegé la planta del exceso de agua.", "water_drop",
                        "plant", plant.Id, "weather", plant.Id);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"No se pudo obtener el clima para la LocationId {plant.LocationId}");
            }
        }
    }

    private static async Task<bool> ReconcileRainForecastsAsync(
        BotanIADbContext db,
        Plant plant,
        WeatherDto weather,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var activeForecasts = await db.Notifications
            .Where(notification => notification.TargetId == plant.Id
                && notification.SourceType == "weather"
                && notification.ExpectedAt != null
                && notification.ResolvedAt == null)
            .ToListAsync(cancellationToken);
        var forecastPeriods = weather.HourlyForecast
            .Where(period => period.ForecastAt > now
                && period.ForecastAt <= now.AddHours(24)
                && IsRainForecast(period))
            .OrderBy(period => period.ForecastAt)
            .GroupBy(period => period.ForecastAt)
            .Select(group => group.First())
            .ToArray();
        var rainEvents = new List<ForecastPeriodDto>();
        DateTimeOffset? lastRainPeriodAt = null;
        foreach (var period in forecastPeriods)
        {
            if (!lastRainPeriodAt.HasValue
                || period.ForecastAt - lastRainPeriodAt.Value > TimeSpan.FromHours(4))
            {
                rainEvents.Add(period);
            }
            lastRainPeriodAt = period.ForecastAt;
        }
        var observedRain = IsObservedRain(weather.Current);
        var rainWasObservedForForecast = false;

        foreach (var notification in activeForecasts)
        {
            var expectedAt = notification.ExpectedAt!.Value;
            if (expectedAt <= now)
            {
                if (observedRain)
                {
                    notification.ExpectedAt = null;
                    notification.Title = "¡Está lloviendo!";
                    notification.Body = "Se registró lluvia. Revisá el drenaje y protegé la planta del exceso de agua.";
                    notification.Priority = "urgent";
                    notification.Icon = "water_drop";
                    rainWasObservedForForecast = true;
                }
                else
                {
                    notification.ResolvedAt = now;
                }
                continue;
            }

            if (!rainEvents.Any(period => period.ForecastAt == expectedAt))
            {
                notification.ResolvedAt = now;
            }
        }

        foreach (var period in rainEvents)
        {
            if (activeForecasts.Any(notification => notification.ExpectedAt == period.ForecastAt
                && notification.ResolvedAt == null))
            {
                continue;
            }

            var hoursUntilRain = Math.Max(1, (int)Math.Ceiling((period.ForecastAt - now).TotalHours));
            db.Notifications.Add(new Notification
            {
                Id = Guid.NewGuid(),
                UserId = plant.OwnerUserId,
                Title = "Pronóstico de lluvia",
                Body = $"Se espera lluvia en aproximadamente {hoursUntilRain} horas. Revisá si necesitás resguardar la planta.",
                Kind = "plant",
                TargetId = plant.Id,
                Icon = "cloud",
                SourceType = "weather",
                SourceId = Guid.NewGuid(),
                Priority = "normal",
                CreatedAt = now,
                ExpectedAt = period.ForecastAt
            });
        }

        return rainWasObservedForForecast;
    }

    private static bool IsRainForecast(ForecastPeriodDto period) =>
        period.ConditionCode is >= 200 and < 600
        || period.RainProbabilityPercent >= 70
        || period.RainVolumeMm > 0;

    private static bool IsObservedRain(CurrentWeatherDto current) =>
        current.RainLastHourMm > 0
        || current.ConditionCode is >= 200 and < 400 or >= 500 and < 600;

    private static NotificationAction? EvaluateClimateRisk(
        string environment, string? lifecycleStage, decimal temperature, decimal windSpeedKmh)
    {
        var env = (environment ?? string.Empty).ToLowerInvariant();
        var stage = (lifecycleStage ?? "mature").ToLowerInvariant();

        // 1. Helada (en exterior o cubierta) según etapa de desarrollo / edad
        if (env is "outdoor" or "covered")
        {
            bool isFrostRisk = stage switch
            {
                // Plantines: altamente vulnerables a daños o muerte entre 0 °C y 4 °C (incluye heladas agrometeorológicas)
                "seedling" => temperature <= 4m,
                // Plantas adultas / juveniles: sufren congelamiento y daño tisular a 0 °C o menos
                _ => temperature <= 0m
            };

            if (isFrostRisk)
            {
                return new NotificationAction("urgent", "¡Helada en curso!", "La temperatura cayó críticamente. Entrá la planta ya.", "ac_unit");
            }
        }

        // 2. Vientos fuertes (en exterior) según etapa de desarrollo / edad
        if (env == "outdoor")
        {
            bool isWindRisk = stage switch
            {
                // Plantín: vientos > 25 km/h estrangulan o quiebran tallos tiernos y raíces jóvenes
                "seedling" => windSpeedKmh > 25m,
                // Planta adulta: vientos > 40 km/h quiebran ramas principales y provocan estrés hídrico severo
                _ => windSpeedKmh > 40m
            };

            if (isWindRisk)
            {
                return new NotificationAction("urgent", "¡Vientos muy fuertes!", "Poné la planta a resguardo por el viento.", "air");
            }
        }

        // 3. Ola de calor (> 35 °C en cualquier ambiente)
        if (temperature > 35m)
        {
            return new NotificationAction("urgent", "Ola de Calor", "Controlá la humedad. Evitá el sol directo.", "wb_sunny");
        }

        return null;
    }

    private async Task UpsertNotificationAsync(
        BotanIADbContext db, Guid userId, string priority, string title, string body, string icon,
        string kind, Guid? targetId, string sourceType, Guid sourceId)
    {
        var existing = await db.Notifications
            .FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == sourceType && n.SourceId == sourceId);

        if (existing != null)
        {
            if (existing.ResolvedAt == null && (existing.Priority != priority || existing.Title != title))
            {
                existing.Priority = priority;
                existing.Title = title;
                existing.Body = body;
                existing.Icon = icon;
                existing.CreatedAt = DateTimeOffset.UtcNow;
            }
        }
        else
        {
            var notification = new Notification
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = title,
                Body = body,
                Kind = kind,
                TargetId = targetId,
                Icon = icon,
                SourceType = sourceType,
                SourceId = sourceId,
                Priority = priority,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Notifications.Add(notification);
        }
    }
}

internal record NotificationAction(string Priority, string Title, string Body, string Icon);

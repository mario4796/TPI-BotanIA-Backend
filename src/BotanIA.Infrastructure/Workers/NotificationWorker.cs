using Microsoft.Extensions.Hosting;
using BotanIA.Application.Climate;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants;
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
                var db = scope.ServiceProvider.GetRequiredService<BotanIADbContext>();
                var weatherService = scope.ServiceProvider.GetRequiredService<IWeatherService>();
                var dispatcher = scope.ServiceProvider.GetService<INotificationDispatcher>();
                var outbreakRepository = scope.ServiceProvider.GetService<IOutbreakRepository>();

                var now = DateTimeOffset.UtcNow;
                var pendingDispatch = new List<NotificationDispatchItem>();

                await GenerateRecurringTasksAsync(db, stoppingToken);
                await ResolveCompletedTaskNotificationsAsync(db, now, stoppingToken);
                await ProcessTaskNotificationsAsync(db, pendingDispatch, now, stoppingToken);
                await ProcessClimateRisksAsync(db, weatherService, pendingDispatch, stoppingToken);
                if (outbreakRepository is not null)
                {
                    await outbreakRepository.ExpireStaleOutbreaksAsync(now, stoppingToken);
                }

                await db.SaveChangesAsync(stoppingToken);

                if (dispatcher is not null)
                {
                    await dispatcher.DispatchBatchAsync(pendingDispatch, stoppingToken);
                    await dispatcher.FlushPendingTelegramAsync(stoppingToken);
                    await dispatcher.FlushPendingEmailAsync(stoppingToken);
                }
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

        // 1. Ahora traemos el Id y el LifecycleStage
        var activePlants = await db.Plants
            .Where(p => p.ArchivedAt == null)
            .ToListAsync(stoppingToken);
        var speciesById = await db.Species
            .ToDictionaryAsync(s => s.Id, stoppingToken);

        foreach (var plant in activePlants)
        {
            var entity = plant;
            var plantId = entity.Id;
            var isSeed = entity.LifecycleStage == "seed";
            speciesById.TryGetValue(entity.SpeciesId ?? Guid.Empty, out var species);
            var wateringFrequency = WateringFrequencyCalculator.Calculate(
                species?.BaseWateringIntervalHours,
                species?.Category,
                entity.LifecycleStage,
                entity.Environment,
                entity.PotType);
            if (entity.CalculatedWateringIntervalHours != wateringFrequency.IntervalHours
                || entity.WateringSource != wateringFrequency.Source)
            {
                entity.CalculatedWateringIntervalHours = wateringFrequency.IntervalHours;
                entity.WateringSource = wateringFrequency.Source;
                entity.UpdatedAt = now;
            }

            var hasPendingTask = await db.PlantTasks
                .AnyAsync(t => t.PlantId == plantId && t.ActionType == "water" && t.Status == "pending", stoppingToken);

            if (!hasPendingTask)
            {
                var lastCompleted = await db.PlantTasks
                    .Where(t => t.PlantId == plantId && t.ActionType == "water" && t.Status == "completed")
                    .OrderByDescending(t => t.CompletedAt)
                    .FirstOrDefaultAsync(stoppingToken);

                var frequencyHours = entity.CalculatedWateringIntervalHours
                    ?? wateringFrequency.IntervalHours;
                var nextDueDate = lastCompleted?.CompletedAt?.AddHours(frequencyHours)
                    ?? now.AddHours(frequencyHours);

                var newTask = new PlantTask
                {
                    Id = Guid.NewGuid(),
                    PlantId = plantId,
                    ActionType = "water",
                    Title = isSeed ? "Confirmar humedad" : "Riego",
                    Instructions = isSeed
                        ? "Verificá que el sustrato no esté seco."
                        : "Regá la planta asegurando que el agua drene correctamente.",
                    Status = "pending",
                    DueAt = nextDueDate,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                db.PlantTasks.Add(newTask);
            }
        }
    }

    private async Task ProcessTaskNotificationsAsync(
        BotanIADbContext db,
        ICollection<NotificationDispatchItem> pendingDispatch,
        DateTimeOffset now,
        CancellationToken stoppingToken)
    {
        var pendingTasksWithUsers = await (
            from task in db.PlantTasks
            where (task.ActionType == "water"
                   || task.ActionType == "climate"
                   || task.ActionType == "diagnosis")
                  && task.Status == "pending"
                  && task.DueAt != null
            join plant in db.Plants on task.PlantId equals plant.Id
            where plant.ArchivedAt == null
            select new
            {
                Task = task,
                OwnerUserId = plant.OwnerUserId,
                PlantName = plant.Name // Traemos el nombre de la planta
            }
        ).ToListAsync(stoppingToken);

        foreach (var item in pendingTasksWithUsers)
        {
            var task = item.Task;
            var ownerId = item.OwnerUserId;
            var hoursUntilDue = (task.DueAt!.Value - now).TotalHours;
            var icon = task.ActionType switch
            {
                "climate" => "cloud",
                "diagnosis" => "health_and_safety",
                _ => "water_drop"
            };

            if (task.ActionType == "water" && hoursUntilDue <= 0)
            {
                await UpsertNotificationAsync(db, pendingDispatch, ownerId, "urgent",
                    $"¡Riego atrasado: {item.PlantName}!",
                    $"Tu {item.PlantName} necesita agua urgente.",
                    "water_drop", "plant", task.PlantId, "task", task.Id, task.ActionType, stoppingToken);
            }
            else if (hoursUntilDue <= 5)
            {
                var title = task.ActionType == "water"
                    ? $"Riego para {item.PlantName}"
                    : $"{task.Title}: {item.PlantName}";
                var body = string.IsNullOrWhiteSpace(task.Instructions)
                    ? $"Hoy tenés un cuidado pendiente para tu {item.PlantName}."
                    : task.Instructions;

                await UpsertNotificationAsync(
                    db,
                    pendingDispatch,
                    ownerId,
                    "normal",
                    title,
                    body,
                    icon,
                    "plant",
                    task.PlantId,
                    "task",
                    task.Id,
                    task.ActionType,
                    stoppingToken);
            }
        }

    }

    private static async Task ResolveCompletedTaskNotificationsAsync(
        BotanIADbContext db,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var staleNotifications = await (
            from notification in db.Notifications
            join task in db.PlantTasks on notification.SourceId equals task.Id
            where notification.SourceType == "task"
                  && notification.ResolvedAt == null
                  && task.Status != "pending"
            select notification
        ).ToListAsync(cancellationToken);

        foreach (var notification in staleNotifications)
        {
            notification.ResolvedAt = now;
        }
    }

    private async Task ProcessClimateRisksAsync(
        BotanIADbContext db,
        IWeatherService weatherService,
        ICollection<NotificationDispatchItem> pendingDispatch,
        CancellationToken stoppingToken)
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

                await ReconcileRainForecastsAsync(
                    db,
                    pendingDispatch,
                    plant,
                    weatherData,
                    DateTimeOffset.UtcNow,
                    stoppingToken);

                var activeObservedRain = await db.Notifications
                    .Where(notification => notification.TargetId == plant.Id
                        && notification.SourceType == "weather"
                        && notification.ExpectedAt == null
                        && notification.ResolvedAt == null
                        && notification.Title.StartsWith("¡Está lloviendo"))
                    .OrderBy(notification => notification.CreatedAt)
                    .ToListAsync(stoppingToken);
                foreach (var duplicate in activeObservedRain.Skip(1))
                {
                    duplicate.ResolvedAt = DateTimeOffset.UtcNow;
                }

                var alreadyNotifiedRain = activeObservedRain.Count > 0;

                decimal temp = weatherData.Current.TemperatureCelsius;
                decimal wind = weatherData.Current.WindSpeedKmh;
                var risk = EvaluateClimateRisk(plant.Environment!, plant.LifecycleStage, temp, wind);

                if (risk is not null && (!risk.Title.StartsWith("¡Está lloviendo") || !alreadyNotifiedRain))
                {
                    await UpsertNotificationAsync(db, pendingDispatch, plant.OwnerUserId, risk.Priority,
                        $"{risk.Title}: {plant.Name}",
                        $"{risk.Body} (Planta: {plant.Name})",
                        risk.Icon,
                        "plant", plant.Id, "weather", plant.Id, null, stoppingToken);
                }

                if (IsObservedRain(weatherData.Current) && !alreadyNotifiedRain)
                {
                    await UpsertNotificationAsync(db, pendingDispatch, plant.OwnerUserId, "urgent",
                        $"¡Está lloviendo sobre tu {plant.Name}!",
                        $"Se registró lluvia. Revisá el drenaje y protegé tu {plant.Name} del exceso de agua.",
                        "water_drop",
                        "plant", plant.Id, "weather", plant.Id, null, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"No se pudo obtener el clima para la LocationId {plant.LocationId}");
            }
        }
    }

    private static async Task ReconcileRainForecastsAsync(
        BotanIADbContext db,
        ICollection<NotificationDispatchItem> pendingDispatch,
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

        foreach (var duplicate in activeForecasts
            .GroupBy(notification => notification.ExpectedAt)
            .SelectMany(group => group.OrderBy(notification => notification.CreatedAt).Skip(1)))
        {
            duplicate.ResolvedAt = now;
        }

        activeForecasts = activeForecasts
            .GroupBy(notification => notification.ExpectedAt)
            .Select(group => group.OrderBy(notification => notification.CreatedAt).First())
            .ToList();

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
        foreach (var notification in activeForecasts)
        {
            var expectedAt = notification.ExpectedAt!.Value;
            if (expectedAt <= now)
            {
                if (observedRain)
                {
                    notification.ExpectedAt = null;
                    notification.Title = $"¡Está lloviendo sobre tu {plant.Name}!";
                    notification.Body = $"Se registró lluvia. Revisá el drenaje y protegé tu {plant.Name} del exceso de agua.";
                    notification.Priority = "urgent";
                    notification.Icon = "water_drop";
                    notification.SentViaPush = false;
                    notification.SentViaTelegram = false;
                    notification.TelegramAttempts = 0;
                    notification.TelegramLastError = null;
                    notification.SentViaEmail = false;
                    notification.EmailAttempts = 0;
                    notification.EmailLastError = null;
                    pendingDispatch.Add(new NotificationDispatchItem(notification));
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
            var forecastNotification = new Notification
            {
                Id = Guid.NewGuid(),
                UserId = plant.OwnerUserId,
                Title = $"Pronóstico de lluvia: {plant.Name}",
                Body = $"Se espera lluvia en aprox {hoursUntilRain} horas. Revisá si necesitás resguardar tu {plant.Name}.",
                Kind = "plant",
                TargetId = plant.Id,
                Icon = "cloud",
                SourceType = "weather",
                SourceId = Guid.NewGuid(),
                Priority = "normal",
                CreatedAt = now,
                ExpectedAt = period.ForecastAt
            };
            db.Notifications.Add(forecastNotification);
            pendingDispatch.Add(new NotificationDispatchItem(forecastNotification));
        }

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

        if (env is "outdoor" or "covered")
        {
            bool isFrostRisk = stage switch
            {
                "seedling" => temperature <= 4m,
                _ => temperature <= 0m
            };

            if (isFrostRisk)
            {
                return new NotificationAction("urgent", "¡Helada en curso!", "La temperatura cayó críticamente. Ponela a resguardo.", "ac_unit");
            }
        }

        if (env == "outdoor")
        {
            bool isWindRisk = stage switch
            {
                "seedling" => windSpeedKmh > 25m,
                _ => windSpeedKmh > 40m
            };

            if (isWindRisk)
            {
                return new NotificationAction("urgent", "¡Vientos muy fuertes!", "Ponela a resguardo por el viento.", "air");
            }
        }

        if (temperature > 35m)
        {
            return new NotificationAction("urgent", "Ola de Calor", "Controlá la humedad. Evitá el sol directo.", "wb_sunny");
        }

        return null;
    }

    private static async Task UpsertNotificationAsync(
        BotanIADbContext db,
        ICollection<NotificationDispatchItem> pendingDispatch,
        Guid userId,
        string priority,
        string title,
        string body,
        string icon,
        string kind,
        Guid? targetId,
        string sourceType,
        Guid sourceId,
        string? taskActionType = null,
        CancellationToken cancellationToken = default)
    {
        var existing = await db.Notifications
            .FirstOrDefaultAsync(
                n => n.UserId == userId && n.SourceType == sourceType && n.SourceId == sourceId,
                cancellationToken);

        if (existing != null)
        {
            if (existing.ResolvedAt == null && (existing.Priority != priority || existing.Title != title))
            {
                var escalatedToUrgent = !string.Equals(existing.Priority, "urgent", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(priority, "urgent", StringComparison.OrdinalIgnoreCase);
                existing.Priority = priority;
                existing.Title = title;
                existing.Body = body;
                existing.Icon = icon;
                existing.CreatedAt = DateTimeOffset.UtcNow;

                if (escalatedToUrgent)
                {
                    existing.SentViaPush = false;
                    existing.SentViaTelegram = false;
                    existing.TelegramAttempts = 0;
                    existing.TelegramLastError = null;
                    existing.SentViaEmail = false;
                    existing.EmailAttempts = 0;
                    existing.EmailLastError = null;
                    pendingDispatch.Add(new NotificationDispatchItem(existing, taskActionType));
                }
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
            pendingDispatch.Add(new NotificationDispatchItem(notification, taskActionType));
        }
    }
}

internal record NotificationAction(string Priority, string Title, string Body, string Icon);
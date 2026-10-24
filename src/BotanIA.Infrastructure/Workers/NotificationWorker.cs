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
                     && p.ArchivedAt == null)
            .ToListAsync(stoppingToken);

        foreach (var plant in plantsToCheck)
        {
            try
            {
                var weatherData = await weatherService.GetByLocationIdAsync(plant.LocationId, stoppingToken);
                if (weatherData?.Current == null) continue;

                string weatherCondition = weatherData.Current.Condition;
                decimal temp = weatherData.Current.TemperatureCelsius;

                decimal wind = weatherData.Current.WindSpeedKmh; 
                var risk = EvaluateClimateRisk(plant.Environment!, plant.LifecycleStage, weatherCondition, temp, wind, hoursUntilEvent: 0);

                if (risk != null)
                {
                    await UpsertNotificationAsync(db, plant.OwnerUserId, risk.Priority,
                        risk.Title, risk.Body, risk.Icon,
                        "plant", plant.Id, "weather", plant.Id);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"No se pudo obtener el clima para la LocationId {plant.LocationId}");
            }
        }
    }

    private static NotificationAction? EvaluateClimateRisk(
        string environment, string? lifecycleStage, string weatherCondition, decimal temperature, decimal windSpeedKmh, int hoursUntilEvent)
    {
        var env = (environment ?? string.Empty).ToLowerInvariant();
        var stage = (lifecycleStage ?? "mature").ToLowerInvariant();

        // 1. Lluvia / Tormenta en exterior
        if (env == "outdoor" && weatherCondition is "Rain" or "Storm")
        {
            if (hoursUntilEvent <= 0)
                return new NotificationAction("urgent", "¡Está lloviendo!", "Entrá la planta o protejela del exceso de agua.", "water_drop");
            if (hoursUntilEvent <= 5)
                return new NotificationAction("normal", "Pronóstico de lluvia", "Va a llover pronto. Preparate para resguardar la planta.", "cloud");
        }

        // 2. Helada (en exterior o cubierta) según etapa de desarrollo / edad
        if ((env is "outdoor" or "covered") && hoursUntilEvent <= 0)
        {
            bool isFrostRisk = stage switch
            {
                // Plantines: altamente vulnerables a daños o muerte entre 0 °C y 4 °C (incluye heladas agrometeorológicas)
                "seedling" => temperature <= 4m,
                // Semillas: altamente resistentes al frío extremo en reposo latente (sin agua libre)
                "seed" => false,
                // Plantas adultas / juveniles: sufren congelamiento y daño tisular a 0 °C o menos
                _ => temperature <= 0m
            };

            if (isFrostRisk)
            {
                return new NotificationAction("urgent", "¡Helada en curso!", "La temperatura cayó críticamente. Entrá la planta ya.", "ac_unit");
            }
        }

        // 3. Vientos fuertes (en exterior) según etapa de desarrollo / edad
        if (env == "outdoor" && hoursUntilEvent <= 0)
        {
            bool isWindRisk = stage switch
            {
                // Semilla: vientos > 20 km/h resecan la capa superficial o vuelan el sustrato
                "seed" => windSpeedKmh > 20m,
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

        // 4. Ola de calor (> 35 °C en cualquier ambiente)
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

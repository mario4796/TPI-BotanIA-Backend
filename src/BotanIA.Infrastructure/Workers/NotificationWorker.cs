using Microsoft.Extensions.Hosting;
using BotanIA.Application.Climate;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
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
                var pushService = scope.ServiceProvider.GetService<IPushNotificationService>();

                var now = DateTimeOffset.UtcNow;

                await GenerateRecurringTasksAsync(db, stoppingToken);
                await ProcessWateringTasksAsync(db, pushService, now, stoppingToken);
                await ProcessClimateRisksAsync(db, weatherService, pushService, stoppingToken);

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

    private async Task ProcessWateringTasksAsync(BotanIADbContext db, IPushNotificationService? pushService, DateTimeOffset now, CancellationToken stoppingToken)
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
                await UpsertNotificationAsync(db, pushService, ownerId, "urgent",
                    "¡Riego atrasado!", "La planta necesita agua urgente.", "water_drop",
                    "plant", task.PlantId, "task", task.Id, stoppingToken);
            }
            else if (hoursUntilDue <= 5)
            {
                await UpsertNotificationAsync(db, pushService, ownerId, "normal",
                    "Riego programado", "Hoy te toca regar esta planta.", "water_drop",
                    "plant", task.PlantId, "task", task.Id, stoppingToken);
            }
        }
    }

    private async Task ProcessClimateRisksAsync(BotanIADbContext db, IWeatherService weatherService, IPushNotificationService? pushService, CancellationToken stoppingToken)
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

                var risk = EvaluateClimateRisk(plant.Environment!, weatherCondition, temp, wind, hoursUntilEvent: 0);

                if (risk != null)
                {
                    await UpsertNotificationAsync(db, pushService, plant.OwnerUserId, risk.Priority,
                        risk.Title, risk.Body, risk.Icon,
                        "plant", plant.Id, "weather", plant.Id, stoppingToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "No se pudo obtener el clima para la LocationId {LocationId}", plant.LocationId);
            }
        }
    }

    private static NotificationAction? EvaluateClimateRisk(
        string environment, string weatherCondition, decimal temperature, decimal windSpeedKmh, int hoursUntilEvent)
    {
        return (environment, weatherCondition, temperature, windSpeedKmh, hoursUntilEvent) switch
        {
            ("outdoor", "Rain" or "Storm", _, _, <= 0)
                => new NotificationAction("urgent", "¡Está lloviendo!", "Entrá la planta o protejela del exceso de agua.", "water_drop"),
            ("outdoor", "Rain" or "Storm", _, _, <= 5)
                => new NotificationAction("normal", "Pronóstico de lluvia", "Va a llover pronto. Preparate para resguardar la planta.", "cloud"),
            ("outdoor" or "covered", _, < 5m, _, <= 0)
                => new NotificationAction("urgent", "¡Helada en curso!", "La temperatura cayó críticamente. Entrá la planta ya.", "ac_unit"),
            ("outdoor" or "Outdoor", _, _, > 1m, <= 0)
                => new NotificationAction("urgent", "¡Vientos muy fuertes!", "Poné la planta a resguardo por el viento.", "air"),
            (_, _, > 35m, _, _)
                => new NotificationAction("urgent", "Ola de Calor", "Controlá la humedad. Evitá el sol directo.", "wb_sunny"),
            _ => null
        };
    }

    private async Task UpsertNotificationAsync(
        BotanIADbContext db, IPushNotificationService? pushService, Guid userId, string priority, string title, string body, string icon,
        string kind, Guid? targetId, string sourceType, Guid sourceId, CancellationToken cancellationToken = default)
    {
        var existing = await db.Notifications
            .FirstOrDefaultAsync(n => n.UserId == userId && n.SourceType == sourceType && n.SourceId == sourceId, cancellationToken);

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

            // Disparar la notificación push si el servicio está disponible
            if (pushService != null)
            {
                var targetUrl = kind == "plant" && targetId.HasValue ? $"/ficha/{targetId}" : "/inicio";
                var message = new PushNotificationMessage(
                    Title: title,
                    Body: body,
                    TargetUrl: targetUrl,
                    Icon: "/logos/favicon.svg",
                    Tag: $"{sourceType}-{sourceId}",
                    Priority: priority
                );

                // No bloqueamos el worker si el push gateway tarda
                _ = Task.Run(async () =>
                {
                    try
                    {
                        await pushService.SendToUserAsync(userId, message, CancellationToken.None);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error enviando notificación push automática para el usuario {UserId}", userId);
                    }
                });
            }
        }
    }
}

internal record NotificationAction(string Priority, string Title, string Body, string Icon);

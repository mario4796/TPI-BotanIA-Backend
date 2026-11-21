using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.Commands;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications;

public sealed class NotificationService : INotificationService
{
    private static readonly HashSet<string> Kinds = ["plant", "device", "general"];
    private static readonly HashSet<string> SourceTypes = ["task", "sensor", "diagnosis", "weather", "system", "outbreak"];
    private static readonly HashSet<string> Priorities = ["normal", "urgent"];

    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPlantTaskRepository? _plantTasks;
    private readonly INotificationDispatcher? _dispatcher;

    public NotificationService(
        INotificationRepository notifications,
        IUnitOfWork unitOfWork,
        IPlantTaskRepository? plantTasks = null,
        INotificationDispatcher? dispatcher = null)
    {
        _notifications = notifications;
        _unitOfWork = unitOfWork;
        _plantTasks = plantTasks;
        _dispatcher = dispatcher;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var rows = (await _notifications.ListByUserIdAsync(userId, cancellationToken))
            .GroupBy(notification => notification.SourceType == "weather"
                ? new
                {
                    SourceType = notification.SourceType,
                    TargetId = notification.TargetId,
                    Title = notification.Title,
                    Body = notification.Body
                }
                : new
                {
                    SourceType = notification.SourceType,
                    TargetId = notification.TargetId,
                    Title = notification.Title + notification.Id,
                    Body = notification.Body
                })
            .Select(group => group.OrderByDescending(notification => notification.CreatedAt).First())
            .ToArray();
        var plantIds = rows
            .Where(n => n.TargetId.HasValue)
            .Select(n => n.TargetId!.Value)
            .Distinct()
            .ToArray();

        var plantContext = plantIds.Length > 0
            ? await _notifications.GetPlantContextByIdsAsync(plantIds, cancellationToken)
            : null;

        return rows
            .Select(n =>
            {
                string? plantName = null;
                string? imageUrl = null;
                if (n.TargetId.HasValue && plantContext is not null && plantContext.TryGetValue(n.TargetId.Value, out var ctx))
                {
                    plantName = ctx.PlantName;
                    imageUrl = ResolveImageUrl(ctx.PhotoStorageKey);
                }

                return ToDto(n, plantName, imageUrl);
            })
            .ToArray();
    }

    public async Task<bool> ResolveAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _notifications.GetByIdForUserAsync(id, userId, cancellationToken);
        if (notification is null)
        {
            return false;
        }

        var now = DateTimeOffset.UtcNow;
        notification.ResolvedAt = now;
        notification.ReadAt ??= now;

        if (notification.SourceType == "task" && _plantTasks is not null)
        {
            var task = await _plantTasks.GetByIdAsync(notification.SourceId, cancellationToken);
            if (task is not null && task.Status == "pending")
            {
                task.Status = "completed";
                task.CompletedAt = now;
                task.UpdatedAt = now;
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> MarkReadAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var notification = await _notifications.GetByIdForUserAsync(id, userId, cancellationToken);
        if (notification is null)
        {
            return false;
        }

        if (notification.ReadAt is null)
        {
            notification.ReadAt = DateTimeOffset.UtcNow;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return true;
    }

    public async Task MarkAllReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var rows = await _notifications.ListByUserIdAsync(userId, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var changed = false;

        foreach (var notification in rows)
        {
            if (notification.ReadAt is null)
            {
                notification.ReadAt = now;
                changed = true;
            }
        }

        if (changed)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<NotificationDto> CreateAsync(
        CreateNotificationCommand command,
        CancellationToken cancellationToken = default)
    {
        var title = RequireText(command.Title, "El título del aviso no puede estar vacío.");
        var body = RequireText(command.Body, "El texto del aviso no puede estar vacío.");
        var icon = RequireText(command.Icon, "El ícono del aviso no puede estar vacío.");
        var kind = command.Kind.Trim();
        var sourceType = command.SourceType.Trim();
        var priority = string.IsNullOrWhiteSpace(command.Priority) ? "normal" : command.Priority.Trim();
        var actionLabel = string.IsNullOrWhiteSpace(command.ActionLabel)
            ? null
            : command.ActionLabel.Trim();

        if (!Kinds.Contains(kind))
        {
            throw new InvalidOperationException("El tipo de aviso tiene que ser plant, device o general.");
        }

        if (!SourceTypes.Contains(sourceType))
        {
            throw new InvalidOperationException("El origen tiene que ser task, sensor, diagnosis, weather, system u outbreak.");
        }

        if (!Priorities.Contains(priority))
        {
            throw new InvalidOperationException("La prioridad tiene que ser normal o urgent.");
        }

        if (command.SourceId == Guid.Empty)
        {
            throw new InvalidOperationException("El aviso necesita el id de su origen.");
        }

        if (kind is "plant" or "device")
        {
            if (command.TargetId is null || command.TargetId == Guid.Empty)
            {
                throw new InvalidOperationException("Un aviso de planta o dispositivo necesita targetId.");
            }
        }
        else if (command.TargetId is not null)
        {
            throw new InvalidOperationException("Un aviso general deja targetId vacío.");
        }

        var existing = await _notifications.FindBySourceAsync(
            command.UserId,
            sourceType,
            command.SourceId,
            cancellationToken);
        if (existing is not null)
        {
            return ToDto(existing);
        }

        var notification = new Notification
        {
            UserId = command.UserId,
            Title = title,
            Body = body,
            Kind = kind,
            TargetId = command.TargetId,
            Icon = icon,
            ActionLabel = actionLabel,
            SourceType = sourceType,
            SourceId = command.SourceId,
            Priority = priority,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _notifications.AddAsync(notification, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (_dispatcher is not null)
        {
            await _dispatcher.DispatchAsync(notification, cancellationToken: cancellationToken);
        }

        return ToDto(notification);
    }

    private static NotificationDto ToDto(
        Notification notification,
        string? plantName = null,
        string? imageUrl = null) => new(
        notification.Id,
        notification.Title,
        notification.Body,
        notification.Priority,
        notification.Icon,
        notification.TargetId,
        notification.SourceType,
        notification.SourceId,
        notification.CreatedAt,
        notification.ReadAt.HasValue,
        RouteFor(notification),
        notification.ActionLabel,
        plantName,
        imageUrl);

    private static string RouteFor(Notification notification) => notification.Kind switch
    {
        "plant" => $"/ficha/{notification.TargetId}",
        "device" => "/dispositivos",
        _ => "/inicio"
    };

    private static string? ResolveImageUrl(string? storageKey)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return null;
        }

        if (storageKey.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || storageKey.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return storageKey;
        }

        var extension = storageKey.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                        || storageKey.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                        || storageKey.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                        || storageKey.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
            ? ""
            : ".jpg";

        const string baseUrl = "https://localhost:7031/api/plants/photos/";
        return $"{baseUrl}{storageKey}{extension}";
    }

    private static string RequireText(string value, string message)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            throw new InvalidOperationException(message);
        }

        return trimmed;
    }
}

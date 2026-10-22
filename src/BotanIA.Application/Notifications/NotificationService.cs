using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.Commands;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications;

public sealed class NotificationService : INotificationService
{
    private static readonly HashSet<string> Kinds = ["plant", "device", "general"];
    private static readonly HashSet<string> SourceTypes = ["task", "sensor", "diagnosis"];

    private readonly INotificationRepository _notifications;
    private readonly IUnitOfWork _unitOfWork;

    public NotificationService(INotificationRepository notifications, IUnitOfWork unitOfWork)
    {
        _notifications = notifications;
        _unitOfWork = unitOfWork;
    }

    public async Task<IReadOnlyList<NotificationDto>> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var rows = await _notifications.ListByUserIdAsync(userId, cancellationToken);
        return rows.Select(ToDto).ToArray();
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
        var actionLabel = string.IsNullOrWhiteSpace(command.ActionLabel)
            ? null
            : command.ActionLabel.Trim();

        if (!Kinds.Contains(kind))
        {
            throw new InvalidOperationException("El tipo de aviso tiene que ser plant, device o general.");
        }

        if (!SourceTypes.Contains(sourceType))
        {
            throw new InvalidOperationException("El origen tiene que ser task, sensor o diagnosis.");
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
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _notifications.AddAsync(notification, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(notification);
    }

    private static NotificationDto ToDto(Notification notification) => new(
        notification.Id,
        notification.Title,
        notification.Body,
        notification.CreatedAt,
        notification.ReadAt.HasValue,
        RouteFor(notification),
        notification.Icon,
        notification.ActionLabel);

    private static string RouteFor(Notification notification) => notification.Kind switch
    {
        "plant" => $"/ficha/{notification.TargetId}",
        "device" => "/dispositivos",
        _ => "/inicio"
    };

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
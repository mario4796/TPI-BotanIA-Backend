using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications.Interfaces;

/// <summary>Despacha notificaciones a canales externos (Web Push, Telegram y Email) respetando preferencias y horario tranquilo.</summary>
public interface INotificationDispatcher
{
    Task DispatchAsync(
        Notification notification,
        string? taskActionType = null,
        CancellationToken cancellationToken = default);

    Task DispatchBatchAsync(
        IReadOnlyCollection<NotificationDispatchItem> items,
        CancellationToken cancellationToken = default);

    Task<int> FlushPendingTelegramAsync(CancellationToken cancellationToken = default);

    Task<int> FlushPendingEmailAsync(CancellationToken cancellationToken = default);
}

public sealed record NotificationDispatchItem(Notification Notification, string? TaskActionType = null);

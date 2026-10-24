using BotanIA.Application.Notifications.Commands;
using BotanIA.Application.Notifications.DTOs;

namespace BotanIA.Application.Notifications.Interfaces;

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetMineAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> ResolveAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkReadAsync(
        Guid id,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task MarkAllReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<NotificationDto> CreateAsync(
        CreateNotificationCommand command,
        CancellationToken cancellationToken = default);
}

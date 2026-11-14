using BotanIA.Application.Notifications.DTOs;

namespace BotanIA.Application.Notifications.Interfaces;

public interface INotificationPreferencesService
{
    Task<NotificationPreferencesDto?> GetMineAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<NotificationPreferencesDto?> UpdateMineAsync(
        Guid userId,
        UpdateNotificationPreferencesDto request,
        CancellationToken cancellationToken = default);
}

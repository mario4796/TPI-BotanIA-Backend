using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications.Interfaces;

public interface INotificationPreferencesRepository
{
    Task<NotificationPreferences?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<Guid, NotificationPreferences>> GetByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default);
    Task AddAsync(NotificationPreferences preferences, CancellationToken cancellationToken = default);
}

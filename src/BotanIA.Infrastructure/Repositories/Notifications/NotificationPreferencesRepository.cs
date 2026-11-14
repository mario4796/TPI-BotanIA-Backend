using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Notifications;

public sealed class NotificationPreferencesRepository(BotanIADbContext db) : INotificationPreferencesRepository
{
    public Task<NotificationPreferences?> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.NotificationPreferences
            .Include(x => x.Categories)
            .FirstOrDefaultAsync(x => x.UserId == userId, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, NotificationPreferences>> GetByUserIdsAsync(
        IReadOnlyCollection<Guid> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<Guid, NotificationPreferences>();
        }

        return await db.NotificationPreferences
            .Include(x => x.Categories)
            .Where(x => userIds.Contains(x.UserId))
            .ToDictionaryAsync(x => x.UserId, cancellationToken);
    }

    public async Task AddAsync(NotificationPreferences preferences, CancellationToken cancellationToken = default)
        => await db.NotificationPreferences.AddAsync(preferences, cancellationToken);
}

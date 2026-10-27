using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Notifications;

public sealed class PushSubscriptionRepository : IPushSubscriptionRepository
{
    private readonly BotanIADbContext _db;

    public PushSubscriptionRepository(BotanIADbContext db) => _db = db;

    public Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        return _db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint, cancellationToken);
    }

    public async Task<IReadOnlyList<PushSubscription>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _db.PushSubscriptions
            .Where(s => s.UserId == userId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PushSubscription>> ListByUserIdsAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        var idList = userIds.ToList();
        return await _db.PushSubscriptions
            .Where(s => idList.Contains(s.UserId))
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(PushSubscription subscription, CancellationToken cancellationToken = default)
    {
        await _db.PushSubscriptions.AddAsync(subscription, cancellationToken);
    }

    public Task DeleteAsync(PushSubscription subscription, CancellationToken cancellationToken = default)
    {
        _db.PushSubscriptions.Remove(subscription);
        return Task.CompletedTask;
    }

    public async Task DeleteByEndpointAsync(string endpoint, CancellationToken cancellationToken = default)
    {
        var existing = await _db.PushSubscriptions.FirstOrDefaultAsync(s => s.Endpoint == endpoint, cancellationToken);
        if (existing is not null)
        {
            _db.PushSubscriptions.Remove(existing);
        }
    }
}

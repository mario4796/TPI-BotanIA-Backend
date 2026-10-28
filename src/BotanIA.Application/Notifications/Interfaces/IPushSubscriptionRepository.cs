using BotanIA.Domain.Entities;

namespace BotanIA.Application.Notifications.Interfaces;

public interface IPushSubscriptionRepository
{
    Task<PushSubscription?> GetByEndpointAsync(string endpoint, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PushSubscription>> ListByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PushSubscription>> ListByUserIdsAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default);
    Task AddAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
    Task DeleteAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
    Task DeleteByEndpointAsync(string endpoint, CancellationToken cancellationToken = default);
}

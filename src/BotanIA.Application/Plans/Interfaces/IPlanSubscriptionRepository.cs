using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plans.Interfaces;

public interface IPlanSubscriptionRepository
{
    Task AddAsync(PlanSubscription subscription, CancellationToken cancellationToken = default);
    Task<PlanSubscription?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlanSubscription>> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
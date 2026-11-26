using BotanIA.Application.Plans.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plans;

public sealed class PlanSubscriptionRepository : IPlanSubscriptionRepository
{
    private readonly BotanIADbContext _db;

    public PlanSubscriptionRepository(BotanIADbContext db) => _db = db;

    public async Task AddAsync(PlanSubscription subscription, CancellationToken cancellationToken = default)
        => await _db.PlanSubscriptions.AddAsync(subscription, cancellationToken);

    public Task<PlanSubscription?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.PlanSubscriptions.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<PlanSubscription>> GetByUserIdAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
        => await _db.PlanSubscriptions
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(cancellationToken);
}
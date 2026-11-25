using BotanIA.Application.Plans.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Guidance;

public sealed class HealthScanUsageRepository(BotanIADbContext db) : IHealthScanUsageRepository
{
    public Task<int> CountUserUsageInRangeAsync(
        Guid userId,
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        CancellationToken cancellationToken = default) =>
        db.HealthScanUsages.CountAsync(
            x => x.UserId == userId && x.UsedAt >= fromInclusive && x.UsedAt < toExclusive,
            cancellationToken);

    public Task<int> CountPlantUsageInRangeAsync(
        Guid userId,
        Guid plantId,
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        CancellationToken cancellationToken = default) =>
        db.HealthScanUsages.CountAsync(
            x => x.UserId == userId && x.PlantId == plantId && x.UsedAt >= fromInclusive && x.UsedAt < toExclusive,
            cancellationToken);

    public async Task AddAsync(HealthScanUsage usage, CancellationToken cancellationToken = default) =>
        await db.HealthScanUsages.AddAsync(usage, cancellationToken);
}

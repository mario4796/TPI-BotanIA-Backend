using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plans.Interfaces;

public interface IHealthScanUsageRepository
{
    Task<int> CountUserUsageInRangeAsync(
        Guid userId,
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        CancellationToken cancellationToken = default);

    Task<int> CountPlantUsageInRangeAsync(
        Guid userId,
        Guid plantId,
        DateTimeOffset fromInclusive,
        DateTimeOffset toExclusive,
        CancellationToken cancellationToken = default);

    Task AddAsync(HealthScanUsage usage, CancellationToken cancellationToken = default);
}

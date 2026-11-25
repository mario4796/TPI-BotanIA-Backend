using BotanIA.Application.Plans.DTOs;

namespace BotanIA.Application.Plans.Interfaces;

public interface IPlanEntitlementService
{
    Task<bool> IsPremiumAsync(Guid userId, CancellationToken cancellationToken = default);

    Task EnsureCanCreateLocationAsync(Guid userId, CancellationToken cancellationToken = default);

    Task EnsureCanRunHealthScanAsync(Guid userId, Guid plantId, CancellationToken cancellationToken = default);

    Task RecordHealthScanUsageAsync(
        Guid userId,
        Guid plantId,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken = default);

    Task EnsureCanUseTelegramAsync(Guid userId, CancellationToken cancellationToken = default);

    Task EnsureCanUsePlantCompatibilityAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<decimal> GetStoreDiscountPercentAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<PlanEntitlementsDto?> GetEntitlementsSummaryAsync(
        Guid userId,
        Guid? plantId = null,
        CancellationToken cancellationToken = default);
}

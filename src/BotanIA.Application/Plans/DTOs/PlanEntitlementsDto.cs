namespace BotanIA.Application.Plans.DTOs;

public sealed record PlanEntitlementsDto(
    string PlanTier,
    bool IsPremium,
    int? MaxLocations,
    int CurrentLocationsCount,
    decimal StoreDiscountPercent,
    bool TelegramEnabled,
    bool PlantCompatibilityEnabled,
    HealthScanQuotaDto HealthScans);

public sealed record HealthScanQuotaDto(
    bool IsUnlimited,
    int MonthlyUsed,
    int? MonthlyLimit,
    int? MonthlyRemaining,
    int? PlantUsed,
    int? PlantLimit,
    int? PlantRemaining,
    DateTimeOffset ResetsAt);

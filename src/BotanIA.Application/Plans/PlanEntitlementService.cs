using BotanIA.Application.Locations;
using BotanIA.Application.Plans.DTOs;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Options;

namespace BotanIA.Application.Plans;

public sealed class PlanEntitlementService(
    IAppUserRepository users,
    ILocationRepository locations,
    IHealthScanUsageRepository healthScanUsages,
    IOptions<PlanLimitsOptions> options,
    TimeProvider? clock = null) : IPlanEntitlementService
{
    private const string DefaultTimeZoneId = "America/Argentina/Buenos_Aires";
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly PlanLimitsOptions _limits = options.Value;

    public async Task<bool> IsPremiumAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        return IsActivePremium(user);
    }

    public async Task EnsureCanCreateLocationAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (IsActivePremium(user))
        {
            return;
        }

        var maxLocations = Math.Max(1, _limits.FreeMaxLocations);
        var currentLocations = await locations.ListByOwnerAsync(userId, cancellationToken);
        if (currentLocations.Count >= maxLocations)
        {
            throw new PlanLimitExceededException(
                PlanErrorCodes.LocationLimitReached,
                PlanFeatures.MultipleLocations,
                $"Tu plan gratuito incluye hasta {maxLocations} domicilio. Pasate a Plan Premium para administrar múltiples jardines.",
                currentLocations.Count,
                maxLocations);
        }
    }

    public async Task EnsureCanRunHealthScanAsync(
        Guid userId,
        Guid plantId,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (IsActivePremium(user))
        {
            return;
        }

        var (monthStart, nextMonthStart) = GetCurrentMonthWindow(_clock.GetUtcNow(), user?.TimeZone);
        var monthlyLimit = Math.Max(1, _limits.FreeMonthlyHealthScansTotal);
        var monthlyUsed = await healthScanUsages.CountUserUsageInRangeAsync(
            userId,
            monthStart,
            nextMonthStart,
            cancellationToken);

        if (monthlyUsed >= monthlyLimit)
        {
            throw new PlanLimitExceededException(
                PlanErrorCodes.HealthScanMonthlyLimitReached,
                PlanFeatures.HealthScans,
                $"Alcanzaste el límite de {monthlyLimit} escaneos de salud mensuales de tu plan gratuito. Se renueva el {nextMonthStart:dd/MM/yyyy} o podés pasarte a Plan Premium para escaneos ilimitados.",
                monthlyUsed,
                monthlyLimit,
                nextMonthStart);
        }

        var perPlantLimit = Math.Max(1, _limits.FreeMonthlyHealthScansPerPlant);
        var plantUsed = await healthScanUsages.CountPlantUsageInRangeAsync(
            userId,
            plantId,
            monthStart,
            nextMonthStart,
            cancellationToken);

        if (plantUsed >= perPlantLimit)
        {
            throw new PlanLimitExceededException(
                PlanErrorCodes.HealthScanPlantLimitReached,
                PlanFeatures.HealthScans,
                $"Esta planta alcanzó el límite de {perPlantLimit} escaneos de salud mensuales de tu plan gratuito. Se renueva el {nextMonthStart:dd/MM/yyyy} o podés pasarte a Plan Premium.",
                plantUsed,
                perPlantLimit,
                nextMonthStart);
        }
    }

    public async Task RecordHealthScanUsageAsync(
        Guid userId,
        Guid plantId,
        DateTimeOffset usedAt,
        CancellationToken cancellationToken = default)
    {
        await healthScanUsages.AddAsync(new HealthScanUsage
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PlantId = plantId,
            UsedAt = usedAt
        }, cancellationToken);
    }

    public async Task EnsureCanUseTelegramAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await IsPremiumAsync(userId, cancellationToken))
        {
            throw new PremiumFeatureRequiredException(
                PlanFeatures.Telegram,
                "La integración y alertas por Telegram son exclusivas del Plan Premium.");
        }
    }

    public async Task EnsureCanUsePlantCompatibilityAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await IsPremiumAsync(userId, cancellationToken))
        {
            throw new PremiumFeatureRequiredException(
                PlanFeatures.PlantCompatibility,
                "La compatibilidad entre plantas por ambiente es una función exclusiva del Plan Premium.");
        }
    }

    public async Task<decimal> GetStoreDiscountPercentAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!await IsPremiumAsync(userId, cancellationToken))
        {
            return 0m;
        }

        return Math.Clamp(_limits.PremiumStoreDiscountPercent, 0m, 100m);
    }

    public async Task<PlanEntitlementsDto?> GetEntitlementsSummaryAsync(
        Guid userId,
        Guid? plantId = null,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null)
        {
            return null;
        }

        var now = _clock.GetUtcNow();
        var isPremium = user.IsPremium(now);
        var normalizedTier = user.EffectivePlanTier(now);
        var currentLocations = await locations.ListByOwnerAsync(userId, cancellationToken);
        var (monthStart, nextMonthStart) = GetCurrentMonthWindow(now, user.TimeZone);
        var monthlyUsed = await healthScanUsages.CountUserUsageInRangeAsync(
            userId,
            monthStart,
            nextMonthStart,
            cancellationToken);
        int? plantUsed = plantId.HasValue
            ? await healthScanUsages.CountPlantUsageInRangeAsync(
                userId,
                plantId.Value,
                monthStart,
                nextMonthStart,
                cancellationToken)
            : null;

        var monthlyLimit = isPremium ? (int?)null : Math.Max(1, _limits.FreeMonthlyHealthScansTotal);
        var plantLimit = isPremium ? (int?)null : Math.Max(1, _limits.FreeMonthlyHealthScansPerPlant);
        var monthlyRemaining = monthlyLimit.HasValue ? Math.Max(0, monthlyLimit.Value - monthlyUsed) : (int?)null;
        var plantRemaining = plantLimit.HasValue && plantUsed.HasValue
            ? Math.Max(0, plantLimit.Value - plantUsed.Value)
            : (int?)null;

        return new PlanEntitlementsDto(
            PlanTier: normalizedTier,
            IsPremium: isPremium,
            MaxLocations: isPremium ? null : Math.Max(1, _limits.FreeMaxLocations),
            CurrentLocationsCount: currentLocations.Count,
            StoreDiscountPercent: isPremium ? Math.Clamp(_limits.PremiumStoreDiscountPercent, 0m, 100m) : 0m,
            TelegramEnabled: isPremium,
            PlantCompatibilityEnabled: isPremium,
            HealthScans: new HealthScanQuotaDto(
                IsUnlimited: isPremium,
                MonthlyUsed: monthlyUsed,
                MonthlyLimit: monthlyLimit,
                MonthlyRemaining: monthlyRemaining,
                PlantUsed: plantUsed,
                PlantLimit: plantLimit,
                PlantRemaining: plantRemaining,
                ResetsAt: nextMonthStart));
    }

    public static (DateTimeOffset MonthStartUtc, DateTimeOffset NextMonthStartUtc) GetCurrentMonthWindow(
        DateTimeOffset utcNow,
        string? timeZoneId)
    {
        var tz = ResolveTimeZone(timeZoneId);
        if (tz is null)
        {
            var fixedOffset = TimeSpan.FromHours(-3);
            var localFixed = utcNow.ToOffset(fixedOffset);
            var startFixed = new DateTimeOffset(localFixed.Year, localFixed.Month, 1, 0, 0, 0, fixedOffset);
            return (startFixed.ToUniversalTime(), startFixed.AddMonths(1).ToUniversalTime());
        }

        var localNow = TimeZoneInfo.ConvertTime(utcNow, tz);
        var monthStartLocal = new DateTime(localNow.Year, localNow.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var nextMonthStartLocal = monthStartLocal.AddMonths(1);
        var monthStartUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(monthStartLocal, tz), TimeSpan.Zero);
        var nextMonthStartUtc = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(nextMonthStartLocal, tz), TimeSpan.Zero);
        return (monthStartUtc, nextMonthStartUtc);
    }

    private static TimeZoneInfo? ResolveTimeZone(string? timeZoneId)
    {
        foreach (var candidate in new[] { timeZoneId, DefaultTimeZoneId })
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(candidate.Trim());
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return null;
    }

    private bool IsActivePremium(AppUser? user) =>
        user is not null && user.DisabledAt is null && user.IsPremium(_clock.GetUtcNow());
}

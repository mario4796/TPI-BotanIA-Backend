using BotanIA.Application.Locations;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Options;
using Moq;

namespace BotanIA.Application.Tests.Plans;

public sealed class PlanEntitlementServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _plantId = Guid.NewGuid();
    private readonly Mock<IAppUserRepository> _users = new();
    private readonly Mock<ILocationRepository> _locations = new();
    private readonly Mock<IHealthScanUsageRepository> _usages = new();

    private PlanEntitlementService CreateService(
        PlanLimitsOptions? limits = null,
        DateTimeOffset? utcNow = null)
    {
        var clock = new FixedTimeProvider(utcNow ?? new DateTimeOffset(2026, 11, 24, 15, 0, 0, TimeSpan.Zero));
        return new PlanEntitlementService(
            _users.Object,
            _locations.Object,
            _usages.Object,
            Options.Create(limits ?? new PlanLimitsOptions()),
            clock);
    }

    [Fact]
    public async Task IsPremiumAsync_ReflectsDatabaseChangesWithoutRelogin()
    {
        var user = new AppUser { Id = _userId, Email = "a@b.com", PasswordHash = "h", DisplayName = "A", PlanTier = PlanTiers.Freemium };
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var service = CreateService();

        Assert.False(await service.IsPremiumAsync(_userId));

        user.PlanTier = PlanTiers.Premium;
        Assert.True(await service.IsPremiumAsync(_userId));

        user.PlanTier = PlanTiers.Freemium;
        Assert.False(await service.IsPremiumAsync(_userId));
    }

    [Fact]
    public async Task EnsureCanCreateLocationAsync_EnforcesLimitOnlyForFreemium()
    {
        var user = new AppUser { Id = _userId, Email = "a@b.com", PasswordHash = "h", DisplayName = "A", PlanTier = PlanTiers.Freemium };
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var service = CreateService();

        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        await service.EnsureCanCreateLocationAsync(_userId);

        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync([new Location { OwnerUserId = _userId, Name = "Casa" }]);
        var ex = await Assert.ThrowsAsync<PlanLimitExceededException>(() => service.EnsureCanCreateLocationAsync(_userId));
        Assert.Equal(PlanErrorCodes.LocationLimitReached, ex.LimitCode);
        Assert.Equal(1, ex.Used);
        Assert.Equal(1, ex.Limit);

        user.PlanTier = PlanTiers.Premium;
        await service.EnsureCanCreateLocationAsync(_userId);
    }

    [Fact]
    public async Task EnsureCanRunHealthScanAsync_EnforcesMonthlyAndPerPlantLimits()
    {
        var user = new AppUser { Id = _userId, Email = "a@b.com", PasswordHash = "h", DisplayName = "A", PlanTier = PlanTiers.Freemium };
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var service = CreateService();

        _usages.Setup(r => r.CountUserUsageInRangeAsync(_userId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);
        _usages.Setup(r => r.CountPlantUsageInRangeAsync(_userId, _plantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(3);
        await service.EnsureCanRunHealthScanAsync(_userId, _plantId);

        // Límite por planta (4)
        _usages.Setup(r => r.CountPlantUsageInRangeAsync(_userId, _plantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(4);
        var plantEx = await Assert.ThrowsAsync<PlanLimitExceededException>(() => service.EnsureCanRunHealthScanAsync(_userId, _plantId));
        Assert.Equal(PlanErrorCodes.HealthScanPlantLimitReached, plantEx.LimitCode);
        Assert.Equal(4, plantEx.Used);
        Assert.Equal(4, plantEx.Limit);
        Assert.NotNull(plantEx.ResetsAt);

        // Límite global mensual (20) incluso en una planta sin escaneos previos
        _usages.Setup(r => r.CountUserUsageInRangeAsync(_userId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(20);
        _usages.Setup(r => r.CountPlantUsageInRangeAsync(_userId, _plantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(0);
        var monthlyEx = await Assert.ThrowsAsync<PlanLimitExceededException>(() => service.EnsureCanRunHealthScanAsync(_userId, _plantId));
        Assert.Equal(PlanErrorCodes.HealthScanMonthlyLimitReached, monthlyEx.LimitCode);
        Assert.Equal(20, monthlyEx.Used);
        Assert.Equal(20, monthlyEx.Limit);

        // Premium sin límites
        user.PlanTier = PlanTiers.Premium;
        await service.EnsureCanRunHealthScanAsync(_userId, _plantId);
    }

    [Fact]
    public async Task GetStoreDiscountAndFeatures_ReflectPlanTier()
    {
        var user = new AppUser { Id = _userId, Email = "a@b.com", PasswordHash = "h", DisplayName = "A", PlanTier = PlanTiers.Freemium };
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync([new Location { OwnerUserId = _userId, Name = "Casa" }]);
        _usages.Setup(r => r.CountUserUsageInRangeAsync(_userId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(5);
        _usages.Setup(r => r.CountPlantUsageInRangeAsync(_userId, _plantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(2);

        var service = CreateService();

        Assert.Equal(0m, await service.GetStoreDiscountPercentAsync(_userId));
        await Assert.ThrowsAsync<PremiumFeatureRequiredException>(() => service.EnsureCanUseTelegramAsync(_userId));
        await Assert.ThrowsAsync<PremiumFeatureRequiredException>(() => service.EnsureCanUsePlantCompatibilityAsync(_userId));

        var freeSummary = await service.GetEntitlementsSummaryAsync(_userId, _plantId);
        Assert.NotNull(freeSummary);
        Assert.False(freeSummary!.IsPremium);
        Assert.Equal(1, freeSummary.MaxLocations);
        Assert.Equal(0m, freeSummary.StoreDiscountPercent);
        Assert.Equal(15, freeSummary.HealthScans.MonthlyRemaining);
        Assert.Equal(2, freeSummary.HealthScans.PlantRemaining);

        user.PlanTier = PlanTiers.Premium;
        Assert.Equal(10m, await service.GetStoreDiscountPercentAsync(_userId));
        await service.EnsureCanUseTelegramAsync(_userId);
        await service.EnsureCanUsePlantCompatibilityAsync(_userId);

        var premiumSummary = await service.GetEntitlementsSummaryAsync(_userId, _plantId);
        Assert.NotNull(premiumSummary);
        Assert.True(premiumSummary!.IsPremium);
        Assert.Null(premiumSummary.MaxLocations);
        Assert.Equal(10m, premiumSummary.StoreDiscountPercent);
        Assert.True(premiumSummary.HealthScans.IsUnlimited);
        Assert.Null(premiumSummary.HealthScans.MonthlyRemaining);
    }

    [Fact]
    public async Task GetEntitlementsSummaryAsync_TreatsExpiredPremiumAsFreemium()
    {
        var utcNow = new DateTimeOffset(2026, 11, 24, 15, 0, 0, TimeSpan.Zero);
        var user = new AppUser
        {
            Id = _userId,
            Email = "a@b.com",
            PasswordHash = "h",
            DisplayName = "A",
            PlanTier = PlanTiers.Premium,
            PremiumExpiresAt = utcNow.AddMinutes(-1)
        };
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _locations.Setup(r => r.ListByOwnerAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _usages.Setup(r => r.CountUserUsageInRangeAsync(_userId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _usages.Setup(r => r.CountPlantUsageInRangeAsync(_userId, _plantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = CreateService(utcNow: utcNow);

        Assert.False(await service.IsPremiumAsync(_userId));
        var summary = await service.GetEntitlementsSummaryAsync(_userId, _plantId);

        Assert.NotNull(summary);
        Assert.False(summary!.IsPremium);
        Assert.Equal(PlanTiers.Freemium, summary.PlanTier);
        Assert.Equal(1, summary.MaxLocations);
        Assert.Equal(0m, summary.StoreDiscountPercent);
        Assert.False(summary.TelegramEnabled);
        Assert.False(summary.PlantCompatibilityEnabled);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

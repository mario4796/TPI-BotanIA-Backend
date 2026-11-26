using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Store.Interfaces;
using BotanIA.Application.Users.Interfaces;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Moq;

namespace BotanIA.Application.Tests.Plans;

public sealed class SubscriptionServiceTests
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Mock<IPlanSubscriptionRepository> _subscriptions = new();
    private readonly Mock<IAppUserRepository> _users = new();
    private readonly Mock<IMercadoPagoGateway> _mpGateway = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly DateTimeOffset _utcNow = new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

    private SubscriptionService CreateService(Dictionary<string, string?>? settings = null)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(settings ?? new Dictionary<string, string?>
            {
                ["Subscription:MonthlyPriceArs"] = "8000",
                ["Subscription:DurationDays"] = "30"
            })
            .Build();

        return new SubscriptionService(
            _subscriptions.Object,
            _users.Object,
            _mpGateway.Object,
            _unitOfWork.Object,
            config,
            new FixedTimeProvider(_utcNow));
    }

    [Fact]
    public async Task CreateSubscriptionCheckoutAsync_CreatesPendingSubscriptionAndPreference()
    {
        var user = new AppUser { Id = _userId, Email = "user@botania.test", PasswordHash = "h", DisplayName = "Ana" };
        PlanSubscription? added = null;
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subscriptions
            .Setup(r => r.AddAsync(It.IsAny<PlanSubscription>(), It.IsAny<CancellationToken>()))
            .Callback<PlanSubscription, CancellationToken>((sub, _) => added = sub)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _mpGateway
            .Setup(g => g.CreateSubscriptionPreferenceAsync(
                It.IsAny<Guid>(),
                "user@botania.test",
                It.Is<MpPreferenceItem>(i =>
                    i.ProductId == "botania-premium-monthly" &&
                    i.Quantity == 1 &&
                    i.UnitPrice == 8000m &&
                    i.Title.Contains("30")),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://mp.test/checkout/123");

        var service = CreateService();
        var result = await service.CreateSubscriptionCheckoutAsync(_userId, "user@botania.test");

        Assert.NotNull(added);
        Assert.Equal(added!.Id, result.SubscriptionId);
        Assert.Equal("https://mp.test/checkout/123", result.InitPoint);
        Assert.Equal(_userId, added.UserId);
        Assert.Equal("premium_monthly", added.PlanCode);
        Assert.Equal(30, added.DurationDays);
        Assert.Equal(8000m, added.Amount);
        Assert.Equal("pending", added.Status);
        Assert.Equal(_utcNow, added.CreatedAt);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateSubscriptionCheckoutAsync_UsesDefaultPricingWhenConfigMissing()
    {
        var user = new AppUser { Id = _userId, Email = "user@botania.test", PasswordHash = "h", DisplayName = "Ana" };
        PlanSubscription? added = null;
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subscriptions
            .Setup(r => r.AddAsync(It.IsAny<PlanSubscription>(), It.IsAny<CancellationToken>()))
            .Callback<PlanSubscription, CancellationToken>((sub, _) => added = sub)
            .Returns(Task.CompletedTask);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        _mpGateway
            .Setup(g => g.CreateSubscriptionPreferenceAsync(
                It.IsAny<Guid>(),
                "user@botania.test",
                It.Is<MpPreferenceItem>(i => i.UnitPrice == 9900m),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync("https://mp.test/default");

        var service = CreateService(new Dictionary<string, string?>());
        var result = await service.CreateSubscriptionCheckoutAsync(_userId, "user@botania.test");

        Assert.Equal(9900m, added!.Amount);
        Assert.Equal(30, added.DurationDays);
        Assert.Equal("https://mp.test/default", result.InitPoint);
    }

    [Fact]
    public async Task CreateSubscriptionCheckoutAsync_ThrowsWhenUserNotFound()
    {
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync((AppUser?)null);

        var service = CreateService();

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.CreateSubscriptionCheckoutAsync(_userId, "missing@botania.test"));
    }

    [Theory]
    [InlineData("0", "30")]
    [InlineData("-100", "30")]
    [InlineData("8000", "0")]
    public async Task CreateSubscriptionCheckoutAsync_ThrowsWhenConfigInvalid(string price, string days)
    {
        var user = new AppUser { Id = _userId, Email = "user@botania.test", PasswordHash = "h", DisplayName = "Ana" };
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var service = CreateService(new Dictionary<string, string?>
        {
            ["Subscription:MonthlyPriceArs"] = price,
            ["Subscription:DurationDays"] = days
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateSubscriptionCheckoutAsync(_userId, "user@botania.test"));
    }

    [Fact]
    public async Task ProcessSubscriptionPaymentAsync_ApprovedPayment_ActivatesPremiumAndUpdatesUser()
    {
        var subscriptionId = Guid.NewGuid();
        var subscription = new PlanSubscription
        {
            Id = subscriptionId,
            UserId = _userId,
            DurationDays = 30,
            Amount = 8000m,
            Status = "pending"
        };
        var user = new AppUser
        {
            Id = _userId,
            Email = "user@botania.test",
            PasswordHash = "h",
            DisplayName = "Ana",
            PlanTier = PlanTiers.Freemium
        };

        _subscriptions.Setup(r => r.GetByIdAsync(subscriptionId, It.IsAny<CancellationToken>())).ReturnsAsync(subscription);
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = CreateService();
        await service.ProcessSubscriptionPaymentAsync(subscriptionId, new MpPaymentDetails("mp-pay-1", "approved", $"sub:{subscriptionId}"));

        Assert.Equal("approved", subscription.Status);
        Assert.Equal("mp-pay-1", subscription.MpPaymentId);
        Assert.Equal(_utcNow, subscription.StartsAt);
        Assert.Equal(_utcNow.AddDays(30), subscription.ExpiresAt);
        Assert.Equal(PlanTiers.Premium, user.PlanTier);
        Assert.Equal(_utcNow.AddDays(30), user.PremiumExpiresAt);
        Assert.Equal(_utcNow, user.UpdatedAt);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessSubscriptionPaymentAsync_RenewalWhileActive_StacksDaysOntoExistingExpiry()
    {
        var subscriptionId = Guid.NewGuid();
        var existingExpiry = _utcNow.AddDays(10);
        var subscription = new PlanSubscription
        {
            Id = subscriptionId,
            UserId = _userId,
            DurationDays = 30,
            Amount = 8000m,
            Status = "pending"
        };
        var user = new AppUser
        {
            Id = _userId,
            Email = "user@botania.test",
            PasswordHash = "h",
            DisplayName = "Ana",
            PlanTier = PlanTiers.Premium,
            PremiumExpiresAt = existingExpiry
        };

        _subscriptions.Setup(r => r.GetByIdAsync(subscriptionId, It.IsAny<CancellationToken>())).ReturnsAsync(subscription);
        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = CreateService();
        await service.ProcessSubscriptionPaymentAsync(subscriptionId, new MpPaymentDetails("mp-pay-2", "approved", $"sub:{subscriptionId}"));

        Assert.Equal(existingExpiry, subscription.StartsAt);
        Assert.Equal(existingExpiry.AddDays(30), subscription.ExpiresAt);
        Assert.Equal(existingExpiry.AddDays(30), user.PremiumExpiresAt);
    }

    [Fact]
    public async Task ProcessSubscriptionPaymentAsync_AlreadyProcessedSubscription_IsIdempotent()
    {
        var subscriptionId = Guid.NewGuid();
        var subscription = new PlanSubscription
        {
            Id = subscriptionId,
            UserId = _userId,
            DurationDays = 30,
            Amount = 8000m,
            Status = "approved",
            MpPaymentId = "mp-pay-1"
        };

        _subscriptions.Setup(r => r.GetByIdAsync(subscriptionId, It.IsAny<CancellationToken>())).ReturnsAsync(subscription);

        var service = CreateService();
        await service.ProcessSubscriptionPaymentAsync(subscriptionId, new MpPaymentDetails("mp-pay-1", "approved", $"sub:{subscriptionId}"));

        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("rejected")]
    [InlineData("cancelled")]
    public async Task ProcessSubscriptionPaymentAsync_RejectedOrCancelled_MarksRejectedWithoutUpgradingUser(string mpStatus)
    {
        var subscriptionId = Guid.NewGuid();
        var subscription = new PlanSubscription
        {
            Id = subscriptionId,
            UserId = _userId,
            DurationDays = 30,
            Amount = 8000m,
            Status = "pending"
        };

        _subscriptions.Setup(r => r.GetByIdAsync(subscriptionId, It.IsAny<CancellationToken>())).ReturnsAsync(subscription);
        _unitOfWork.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var service = CreateService();
        await service.ProcessSubscriptionPaymentAsync(subscriptionId, new MpPaymentDetails("mp-pay-fail", mpStatus, $"sub:{subscriptionId}"));

        Assert.Equal("rejected", subscription.Status);
        Assert.Equal("mp-pay-fail", subscription.MpPaymentId);
        Assert.Null(subscription.StartsAt);
        Assert.Null(subscription.ExpiresAt);
        _users.Verify(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessSubscriptionPaymentAsync_PendingMpStatus_LeavesPendingWithoutSaving()
    {
        var subscriptionId = Guid.NewGuid();
        var subscription = new PlanSubscription
        {
            Id = subscriptionId,
            UserId = _userId,
            DurationDays = 30,
            Amount = 8000m,
            Status = "pending"
        };

        _subscriptions.Setup(r => r.GetByIdAsync(subscriptionId, It.IsAny<CancellationToken>())).ReturnsAsync(subscription);

        var service = CreateService();
        await service.ProcessSubscriptionPaymentAsync(subscriptionId, new MpPaymentDetails("mp-pay-pending", "in_process", $"sub:{subscriptionId}"));

        Assert.Equal("pending", subscription.Status);
        _unitOfWork.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetUserSubscriptionStatusAsync_ReturnsEffectiveTierAndHistory_AndDowngradesExpiredUser()
    {
        var activeExpiry = _utcNow.AddDays(15);
        var user = new AppUser
        {
            Id = _userId,
            Email = "user@botania.test",
            PasswordHash = "h",
            DisplayName = "Ana",
            PlanTier = PlanTiers.Premium,
            PremiumExpiresAt = activeExpiry
        };
        var item = new PlanSubscription
        {
            Id = Guid.NewGuid(),
            UserId = _userId,
            PlanCode = "premium_monthly",
            DurationDays = 30,
            Amount = 8000m,
            Status = "approved",
            StartsAt = _utcNow.AddDays(-15),
            ExpiresAt = activeExpiry,
            CreatedAt = _utcNow.AddDays(-15)
        };

        _users.Setup(r => r.GetByIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        _subscriptions.Setup(r => r.GetByUserIdAsync(_userId, It.IsAny<CancellationToken>())).ReturnsAsync([item]);

        var service = CreateService();
        var activeStatus = await service.GetUserSubscriptionStatusAsync(_userId);

        Assert.True(activeStatus.IsPremium);
        Assert.Equal(PlanTiers.Premium, activeStatus.PlanTier);
        Assert.Equal(activeExpiry, activeStatus.PremiumExpiresAt);
        Assert.Single(activeStatus.History);
        Assert.Equal(item.Id, activeStatus.History[0].Id);

        // Expirada en la BDD
        user.PremiumExpiresAt = _utcNow.AddMinutes(-5);
        var expiredStatus = await service.GetUserSubscriptionStatusAsync(_userId);

        Assert.False(expiredStatus.IsPremium);
        Assert.Equal(PlanTiers.Freemium, expiredStatus.PlanTier);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

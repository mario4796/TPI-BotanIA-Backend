using System.Collections.Concurrent;
using BotanIA.Application.Users;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Store.Interfaces;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Configuration;

namespace BotanIA.Application.Plans;

public sealed class SubscriptionService : ISubscriptionService
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> SubscriptionLocks = new();

    private readonly IPlanSubscriptionRepository _subscriptionRepository;
    private readonly IMercadoPagoGateway _mercadoPagoGateway;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly IAppUserRepository _userRepository;

    public SubscriptionService(
        IPlanSubscriptionRepository subscriptionRepository,
        IAppUserRepository userRepository,
        IMercadoPagoGateway mercadoPagoGateway,
        IUnitOfWork unitOfWork,
        IConfiguration configuration,
        TimeProvider? timeProvider = null)
    {
        _subscriptionRepository = subscriptionRepository;
        _userRepository = userRepository;
        _mercadoPagoGateway = mercadoPagoGateway;
        _unitOfWork = unitOfWork;
        _configuration = configuration;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<SubscriptionCheckoutResponse> CreateSubscriptionCheckoutAsync(
        Guid userId,
        string userEmail,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException($"Usuario no encontrado: {userId}");

        var priceArs = decimal.TryParse(
    _configuration["Subscription:MonthlyPriceArs"],
    System.Globalization.NumberStyles.Number,
    System.Globalization.CultureInfo.InvariantCulture,
    out var parsedPrice)
    ? parsedPrice
    : 9900m;

        var durationDays = int.TryParse(
            _configuration["Subscription:DurationDays"],
            out var parsedDays)
            ? parsedDays
            : 30;

        if (priceArs <= 0m || durationDays <= 0)
            throw new InvalidOperationException("La configuración del plan Premium es inválida.");

        var subscription = new PlanSubscription
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            PlanCode = "premium_monthly",
            DurationDays = durationDays,
            Amount = priceArs,
            Status = "pending",
            CreatedAt = _timeProvider.GetUtcNow()
        };

        await _subscriptionRepository.AddAsync(subscription, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var mpItem = new MpPreferenceItem(
            ProductId: "botania-premium-monthly",
            Title: $"BotanIA Premium ({durationDays} días)",
            Quantity: 1,
            UnitPrice: priceArs);

        var initPoint = await _mercadoPagoGateway.CreateSubscriptionPreferenceAsync(
            subscription.Id,
            userEmail,
            mpItem,
            cancellationToken);

        return new SubscriptionCheckoutResponse(subscription.Id, initPoint);
    }

    public async Task ProcessSubscriptionPaymentAsync(
        Guid subscriptionId,
        MpPaymentDetails payment,
        CancellationToken cancellationToken = default)
    {
        var semaphore = SubscriptionLocks.GetOrAdd(subscriptionId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            var subscription = await _subscriptionRepository.GetByIdAsync(subscriptionId, cancellationToken);
            if (subscription is null || subscription.Status != "pending")
                return;

            if (payment.Status == "approved")
            {
                var user = await _userRepository.GetByIdAsync(subscription.UserId, cancellationToken);
                if (user is null)
                    return;

                var now = _timeProvider.GetUtcNow();
                var baseDate = user.PremiumExpiresAt.HasValue && user.PremiumExpiresAt.Value > now
                    ? user.PremiumExpiresAt.Value
                    : now;

                var expiresAt = baseDate.AddDays(subscription.DurationDays);

                subscription.Status = "approved";
                subscription.MpPaymentId = payment.PaymentId;
                subscription.StartsAt = baseDate;
                subscription.ExpiresAt = expiresAt;

                user.PlanTier = PlanTiers.Premium;
                user.PremiumExpiresAt = expiresAt;
                user.UpdatedAt = now;

                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            else if (payment.Status is "rejected" or "cancelled")
            {
                subscription.Status = "rejected";
                subscription.MpPaymentId = payment.PaymentId;

                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
        }
        finally
        {
            semaphore.Release();
            if (SubscriptionLocks.Count > 1000)
            {
                foreach (var kvp in SubscriptionLocks)
                {
                    if (kvp.Value.CurrentCount > 0)
                        SubscriptionLocks.TryRemove(kvp.Key, out _);
                }
            }
        }
    }

    public async Task<SubscriptionStatusResponse> GetUserSubscriptionStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userRepository.GetByIdAsync(userId, cancellationToken)
            ?? throw new KeyNotFoundException($"Usuario no encontrado: {userId}");

        var now = _timeProvider.GetUtcNow();
        var isPremium = user.IsPremium(now);
        var history = await _subscriptionRepository.GetByUserIdAsync(userId, cancellationToken);

        return new SubscriptionStatusResponse(
            PlanTier: user.EffectivePlanTier(now),
            IsPremium: isPremium,
            PremiumExpiresAt: user.PremiumExpiresAt,
            History: history.Select(s => new SubscriptionHistoryItemDto(
                s.Id,
                s.PlanCode,
                s.DurationDays,
                s.Amount,
                s.Status,
                s.StartsAt,
                s.ExpiresAt,
                s.CreatedAt)).ToList());
    }
}
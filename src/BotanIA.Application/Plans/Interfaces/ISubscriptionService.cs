using BotanIA.Application.Store.Interfaces;

namespace BotanIA.Application.Plans.Interfaces;

public record SubscriptionCheckoutResponse(Guid SubscriptionId, string InitPoint);

public record SubscriptionHistoryItemDto(
    Guid Id,
    string PlanCode,
    int DurationDays,
    decimal Amount,
    string Status,
    DateTimeOffset? StartsAt,
    DateTimeOffset? ExpiresAt,
    DateTimeOffset CreatedAt);

public record SubscriptionStatusResponse(
    string PlanTier,
    bool IsPremium,
    DateTimeOffset? PremiumExpiresAt,
    IReadOnlyList<SubscriptionHistoryItemDto> History);

public interface ISubscriptionService
{
    Task<SubscriptionCheckoutResponse> CreateSubscriptionCheckoutAsync(
        Guid userId,
        string userEmail,
        CancellationToken cancellationToken = default);

    Task ProcessSubscriptionPaymentAsync(
        Guid subscriptionId,
        MpPaymentDetails payment,
        CancellationToken cancellationToken = default);

    Task<SubscriptionStatusResponse> GetUserSubscriptionStatusAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
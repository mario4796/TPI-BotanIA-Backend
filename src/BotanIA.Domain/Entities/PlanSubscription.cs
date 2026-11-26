namespace BotanIA.Domain.Entities;

public class PlanSubscription
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string PlanCode { get; set; } = "premium_monthly";
    public int DurationDays { get; set; } = 30;
    public decimal Amount { get; set; }
    public string Status { get; set; } = "pending";
    public string? MpPaymentId { get; set; }
    public DateTimeOffset? StartsAt { get; set; }
    public DateTimeOffset? ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
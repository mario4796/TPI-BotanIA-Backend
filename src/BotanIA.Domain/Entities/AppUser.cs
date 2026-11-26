using BotanIA.Domain.Constants;

namespace BotanIA.Domain.Entities;

public class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = null!;
    public string PasswordHash { get; set; } = null!;
    public string DisplayName { get; set; } = null!;
    public string Role { get; set; } = "user";
    public string? Phone { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? AvatarUrl { get; set; }
    public string TemperatureUnit { get; set; } = "celsius";
    public string PlanTier { get; set; } = PlanTiers.Freemium;
    public string TimeZone { get; set; } = "America/Argentina/Buenos_Aires";
    public long? TelegramChatId { get; set; }
    public string? TelegramUsername { get; set; }
    public string? TelegramLinkCode { get; set; }
    public DateTimeOffset? TelegramLinkExpiresAt { get; set; }
    public DateTimeOffset? TelegramLinkedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DisabledAt { get; set; }
    public DateTimeOffset? PremiumExpiresAt { get; set; }

    public bool IsPremium() => IsPremium(DateTimeOffset.UtcNow);

    public bool IsPremium(DateTimeOffset utcNow) =>
        PlanTiers.IsPremium(PlanTier)
        && (PremiumExpiresAt is null || PremiumExpiresAt > utcNow);

    public string EffectivePlanTier(DateTimeOffset? utcNow = null) =>
        IsPremium(utcNow ?? DateTimeOffset.UtcNow) ? PlanTiers.Premium : PlanTiers.Freemium;
}

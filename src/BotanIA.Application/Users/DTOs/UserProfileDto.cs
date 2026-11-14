namespace BotanIA.Application.Users.DTOs;

public sealed class UserProfileDto
{
    public Guid Id { get; init; }
    public string Email { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string? Phone { get; init; }
    public DateOnly? BirthDate { get; init; }
    public string? AvatarUrl { get; init; }
    public string TemperatureUnit { get; init; } = "celsius";
    public string PlanTier { get; init; } = "freemium";
    public string Role { get; init; } = "user";
    public string TimeZone { get; init; } = "America/Argentina/Buenos_Aires";
    public bool TelegramLinked { get; init; }
    public string? TelegramUsername { get; init; }
    public DateTimeOffset? TelegramLinkedAt { get; init; }
    public string? LocationName { get; init; }
    public string? City { get; init; }
    public string? Province { get; init; }
    public string? ProvinceGeorefId { get; init; }
    public string? LocalityGeorefId { get; init; }
}

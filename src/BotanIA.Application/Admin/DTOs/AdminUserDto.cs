namespace BotanIA.Application.Admin.DTOs;

public sealed record AdminUserDto(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    string PlanTier,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DisabledAt);

namespace BotanIA.Application.Notifications.DTOs;

public sealed record NotificationCategoryPreferenceDto(
    string Category,
    bool PushEnabled,
    bool EmailEnabled,
    bool TelegramEnabled);

public sealed record NotificationPreferencesDto(
    bool TelegramLinked,
    string? TelegramUsername,
    bool TelegramEnabled,
    bool EmailEnabled,
    bool QuietHoursEnabled,
    string QuietFrom,
    string QuietTo,
    bool UrgentOverride,
    IReadOnlyList<NotificationCategoryPreferenceDto> Categories);

public sealed record UpdateNotificationPreferencesDto(
    bool TelegramEnabled,
    bool EmailEnabled,
    bool QuietHoursEnabled,
    string QuietFrom,
    string QuietTo,
    bool UrgentOverride,
    IReadOnlyList<NotificationCategoryPreferenceDto> Categories);

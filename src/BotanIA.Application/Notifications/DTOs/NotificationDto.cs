namespace BotanIA.Application.Notifications.DTOs;

public sealed record NotificationDto(
    Guid Id,
    string Title,
    string Body,
    DateTimeOffset CreatedAt,
    bool Read,
    string Route,
    string Icon,
    string? ActionLabel);
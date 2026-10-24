namespace BotanIA.Application.Notifications.DTOs;

public sealed record NotificationDto(
    Guid Id,
    string Title,
    string Body,
    string Priority,
    string Icon,
    Guid? TargetId,
    string SourceType,
    DateTimeOffset CreatedAt,
    bool Read,
    string Route,
    string? ActionLabel,
    string? PlantName = null,
    string? ImageUrl = null);

namespace BotanIA.Application.Notifications.DTOs;

public record PushNotificationMessage(
    string Title,
    string Body,
    string? TargetUrl = "/inicio",
    string? Icon = "/logos/favicon.svg",
    string? Badge = "/logos/favicon.svg",
    string? Tag = "botania-alert",
    string Priority = "normal"
);

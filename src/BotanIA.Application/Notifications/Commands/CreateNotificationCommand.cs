namespace BotanIA.Application.Notifications.Commands;

public sealed record CreateNotificationCommand(
    Guid UserId,
    string Title,
    string Body,
    string Kind,
    Guid? TargetId,
    string Icon,
    string? ActionLabel,
    string SourceType,
    Guid SourceId,
    string Priority = "normal");

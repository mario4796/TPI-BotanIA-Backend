namespace BotanIA.Application.Notifications.DTOs;

public record NotificationDto(
    Guid Id,
    string Title,
    string Body,
    string Priority,
    string Icon,
    Guid? TargetId,
    string SourceType,
    Guid SourceId,
    DateTimeOffset CreatedAt,
    bool IsRead,
    string Route,
    string? ActionLabel,
    string? PlantName,
    string? ImageUrl
);
/*public sealed record NotificationDto(
    Guid Id,
    string Title,
    string Body,
    string Kind,
    Guid? TargetId,
    string Icon,
    string? ActionLabel,
    string SourceType,
    string Priority,
    DateTimeOffset? ExpectedAt,
    DateTimeOffset? ReadAt,
    DateTimeOffset CreatedAt);*/
public sealed record DueClimateAlertDto(
    Guid NotificationId,
    Guid LocationId);
public sealed record OverdueTaskAlertDto(
    Guid TaskId,
    Guid PlantId,
    Guid OwnerUserId,
    string PlantName,
    string TaskTitle,
    DateTimeOffset DueAt);
public sealed record CreateClimateAlertCommand(
    Guid UserId,
    Guid PlantId,
    string PlantName,
    DateTimeOffset ExpectedAt,
    string Body);

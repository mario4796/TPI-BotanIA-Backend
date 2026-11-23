using BotanIA.Application.Guidance.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.DTOs;

public sealed record PlantTimelineDto(
    PlantTimelinePlantDto Plant,
    IReadOnlyList<PlantTimelineMilestoneDto> Milestones);

public sealed record PlantTimelinePlantDto(
    string Name,
    string ScientificName,
    string? PhotoStorageKey,
    string PhotoAlt,
    string CaseLabel,
    string Location,
    string BackLink);

public sealed record PlantTimelineMilestoneDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string Status,
    string Title,
    string Source,
    string? ActionBadge,
    string? ExtraBadge,
    string Description,
    PlantTimelineProtocolDto? Protocol,
    bool HasPhoto,
    string? PhotoStorageKey,
    string? PhotoCaption,
    PlantTimelineTelemetryDto? Telemetry,
    IReadOnlyList<PlantTimelineObservationDto> Observations,
    string ObservationPlaceholder,
    Guid? EvaluationId = null,
    EvaluationFeedbackDto? Feedback = null,
    string? ContextualSummary = null,
    IReadOnlyList<string>? ContextualRecommendations = null,
    EvaluationContextUsedDto? ContextUsed = null,
    string EntryType = "assessment",
    bool CanAddObservation = true,
    string? CareNote = null);

public sealed record PlantTimelineProtocolDto(string Title, string Body);

public sealed record PlantTimelineTelemetryDto(
    decimal? Humidity,
    decimal? LightPercent,
    decimal? Temperature);

public sealed record PlantTimelineObservationDto(
    Guid Id,
    string Author,
    DateTimeOffset CreatedAt,
    string Text);

public sealed record CreatePlantTimelineObservationRequest(string? Text);
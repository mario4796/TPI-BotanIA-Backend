using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.DTOs;

public sealed record PlantTimelineObservationRecord(
    Guid Id,
    Guid HealthAssessmentId,
    string Note,
    DateTimeOffset CreatedAt,
    string? AuthorDisplayName);

public sealed record PlantTimelineSourceData(
    string? ScientificName,
    string? CommonName,
    string? LocationName,
    string? AreaName,
    IReadOnlyList<PlantPhoto> Photos,
    IReadOnlyList<HealthAssessment> Assessments,
    IReadOnlyList<Recommendation> Recommendations,
    IReadOnlyList<AiRun> AiRuns,
    IReadOnlyList<PlantTimelineObservationRecord> Observations,
    IReadOnlyList<EvaluationFeedback>? Feedbacks = null,
    IReadOnlyList<CareEvent>? CareEvents = null,
    IReadOnlyList<PlantTask>? CompletedTasks = null,
    IReadOnlyList<PlantTask>? PendingTasks = null);

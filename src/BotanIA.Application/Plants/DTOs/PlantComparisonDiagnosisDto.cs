namespace BotanIA.Application.Plants.DTOs;

public sealed record PlantComparisonDiagnosisDto(
    string HealthStatus,
    decimal Confidence,
    string Summary,
    IReadOnlyList<string> VisibleChanges,
    IReadOnlyList<string> PossibleIssues,
    IReadOnlyList<string> Recommendations,
    DateTimeOffset AssessedAt,
    string ReferencePhotoStorageKey,
    string ReferencePhotoKind,
    DateTimeOffset ReferencePhotoCapturedAt,
    string CurrentPhotoStorageKey,
    Guid? EvaluationId = null,
    string? ContextualSummary = null,
    IReadOnlyList<string>? ContextualRecommendations = null,
    EvaluationContextUsedDto? ContextUsed = null,
    string? ConditionCode = null,
    string? ConditionName = null
);

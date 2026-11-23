namespace BotanIA.Application.Plants.DTOs;

public sealed record PlantEvaluationContextDto(
    string ContextVersion,
    string PromptVersion,
    DateTimeOffset EvaluatedAt,
    Guid PlantId,
    Guid LocationId,
    Guid? AreaId,
    string? AreaName,
    string PlantName,
    string? CommonName,
    string? ScientificName,
    bool SpeciesUncertain,
    string LifecycleStage,
    string? Environment,
    string? PotType,
    decimal? PotVolumeLiters,
    DateTimeOffset ReferencePhotoDate,
    string ReferencePhotoDateSource,
    DateTimeOffset CurrentPhotoDate,
    IReadOnlyList<PlantCareContextItemDto> RecentCareEvents,
    IReadOnlyList<PlantAssessmentContextItemDto> PreviousAssessments,
    IReadOnlyList<PlantFeedbackContextItemDto> RelevantFeedbacks,
    PlantSensorContextDto? Sensor,
    PlantWeatherContextDto? Weather,
    string CanonicalJson,
    string ContextHash,
    EvaluationContextUsedDto Metadata);

public sealed record PlantCareContextItemDto(
    Guid Id,
    DateTimeOffset OccurredAt,
    string CareType,
    decimal? Amount,
    string? Unit,
    string? Notes,
    string Source);

public sealed record PlantAssessmentContextItemDto(
    Guid Id,
    DateTimeOffset AssessedAt,
    string HealthStatus,
    string Summary,
    string Source);

public sealed record PlantFeedbackContextItemDto(
    Guid Id,
    string SourceKind,
    string Scope,
    DateTimeOffset RecordedAt,
    string? Usefulness,
    string? ActionTaken,
    string? Comment,
    string? TargetSummary);

public sealed record PlantSensorContextDto(
    DateTimeOffset? ObservedAt,
    decimal? SoilMoisturePercent,
    decimal? LightPercent,
    decimal? TemperatureC);

public sealed record PlantWeatherContextDto(
    bool Available,
    DateTimeOffset? ObservedAt,
    string? Condition,
    decimal? TemperatureC,
    int? HumidityPercent,
    decimal? RainLastHourMm,
    string? UnavailableReason = null);

public sealed record EvaluationContextUsedDto(
    bool InvokedAi,
    string ContextVersion,
    string PromptVersion,
    int WindowDays,
    int CareEventsCount,
    int PreviousAssessmentsCount,
    int FeedbacksCount,
    int ObservationsCount,
    int GardenGeneralFeedbacksCount,
    bool IncludedSensor,
    bool IncludedWeather,
    IReadOnlyList<Guid> CareEventIds,
    IReadOnlyList<Guid> AssessmentIds,
    IReadOnlyList<Guid> FeedbackIds,
    IReadOnlyList<Guid> ObservationIds,
    IReadOnlyList<string> OmittedItems);

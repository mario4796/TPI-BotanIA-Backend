using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public sealed record PlantEvaluationContextSourceData(
    string? AreaName,
    IReadOnlyList<CareEvent> RecentCareEvents,
    IReadOnlyList<HealthAssessment> PreviousAssessments,
    IReadOnlyList<EvaluationFeedback> RecentFeedbacks,
    IReadOnlyDictionary<Guid, AiRun> RatedAiRuns,
    IReadOnlyList<PlantObservation> RecentObservations,
    DateTimeOffset? SensorObservedAt,
    decimal? SoilMoisturePercent,
    decimal? LightPercent,
    decimal? TemperatureC);

public interface IPlantEvaluationContextRepository
{
    Task<PlantEvaluationContextSourceData> GetPlantContextSourceDataAsync(
        Plant plant,
        DateTimeOffset since,
        DateTimeOffset sensorSince,
        CancellationToken cancellationToken = default);
}

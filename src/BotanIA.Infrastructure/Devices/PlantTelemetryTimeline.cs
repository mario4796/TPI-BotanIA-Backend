using BotanIA.Application.Devices;
using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Devices;

public static class PlantTelemetryTimeline
{
    public static async Task StageAsync(
        BotanIADbContext db,
        Guid deviceId,
        DateTimeOffset observedAt,
        IReadOnlyList<TelemetrySample> samples,
        CancellationToken cancellationToken)
    {
        decimal? Read(string key) => samples
            .Where(sample => sample.Key == key && sample.Quality == "valid")
            .Select(sample => (decimal?)sample.Value)
            .FirstOrDefault();

        var assignments = await db.DevicePlantAssignments
            .AsNoTracking()
            .Where(assignment => assignment.DeviceId == deviceId
                && assignment.AssignedAt <= observedAt
                && (assignment.UnassignedAt == null || observedAt < assignment.UnassignedAt))
            .ToListAsync(cancellationToken);
        foreach (var assignment in assignments)
        {
            var plantId = assignment.PlantId;
            var soil = Read($"soil_moisture_{assignment.Channel + 1}");
            if (soil is null) continue;

            var previous = await db.HealthAssessments
                .AsNoTracking()
                .Where(assessment => assessment.PlantId == plantId && assessment.HealthStatus != "unknown")
                .OrderByDescending(assessment => assessment.AssessedAt)
                .Select(assessment => assessment.HealthStatus)
                .FirstOrDefaultAsync(cancellationToken);

            var transition = PlantTimelineRules.Evaluate(previous, soil.Value, Read("light"), Read("temperature"));
            if (transition is null)
                continue;

            var assessment = new HealthAssessment
            {
                PlantId = plantId,
                HealthStatus = transition.HealthStatus,
                Summary = transition.Summary,
                Source = "rule",
                ConditionLabel = transition.ConditionLabel,
                TriggerCode = "sensor",
                SoilMoisture = soil,
                LightPercent = Read("light"),
                TemperatureC = Read("temperature"),
                AssessedAt = observedAt
            };
            db.HealthAssessments.Add(assessment);

            if (transition.ProtocolBody is not null
                && transition.Priority is not null
                && transition.ActionType is not null)
            {
                db.Recommendations.Add(new Recommendation
                {
                    PlantId = plantId,
                    HealthAssessmentId = assessment.Id,
                    Priority = transition.Priority,
                    ActionType = transition.ActionType,
                    Reason = transition.ProtocolTitle ?? transition.ConditionLabel,
                    Instructions = transition.ProtocolBody,
                    EvidenceSummary = transition.ConditionLabel,
                    Status = "active"
                });
            }
        }
    }
}

using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantEvaluationContextRepository(BotanIADbContext db) : IPlantEvaluationContextRepository
{
    public async Task<PlantEvaluationContextSourceData> GetPlantContextSourceDataAsync(
        Plant plant,
        DateTimeOffset since,
        DateTimeOffset sensorSince,
        CancellationToken cancellationToken = default)
    {
        var areaName = plant.LocationAreaId is Guid areaId
            ? await db.LocationAreas
                .AsNoTracking()
                .Where(area => area.Id == areaId && area.LocationId == plant.LocationId)
                .Select(area => area.Name)
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var careEvents = await db.CareEvents
            .AsNoTracking()
            .Where(care => care.PlantId == plant.Id && care.OccurredAt >= since)
            .OrderByDescending(care => care.OccurredAt)
            .ThenByDescending(care => care.Id)
            .Take(5)
            .ToListAsync(cancellationToken);

        var assessments = await db.HealthAssessments
            .AsNoTracking()
            .Where(assessment => assessment.PlantId == plant.Id
                && assessment.AssessedAt >= since
                && assessment.TriggerCode != "registration"
                && assessment.HealthStatus != "unknown")
            .OrderByDescending(assessment => assessment.AssessedAt)
            .ThenByDescending(assessment => assessment.Id)
            .Take(3)
            .ToListAsync(cancellationToken);

        var feedbacks = await db.EvaluationFeedbacks
            .AsNoTracking()
            .Where(feedback => feedback.AuthorUserId == plant.OwnerUserId
                && feedback.UpdatedAt >= since
                && (feedback.PlantId == plant.Id
                    || (feedback.PlantId == null && feedback.LocationId == plant.LocationId)))
            .OrderByDescending(feedback => feedback.UpdatedAt)
            .ThenByDescending(feedback => feedback.Id)
            .Take(10)
            .ToListAsync(cancellationToken);

        var ratedRunIds = feedbacks
            .Select(feedback => feedback.EvaluationId)
            .Distinct()
            .ToArray();
        var ratedAiRuns = ratedRunIds.Length == 0
            ? new Dictionary<Guid, AiRun>()
            : await db.AiRuns
                .AsNoTracking()
                .Where(run => ratedRunIds.Contains(run.Id))
                .ToDictionaryAsync(run => run.Id, cancellationToken);

        var observations = await db.PlantObservations
            .AsNoTracking()
            .Where(note => note.PlantId == plant.Id
                && note.AuthorUserId == plant.OwnerUserId
                && note.CreatedAt >= since)
            .OrderByDescending(note => note.CreatedAt)
            .ThenByDescending(note => note.Id)
            .Take(5)
            .ToListAsync(cancellationToken);

        var activeAssignment = await db.DevicePlantAssignments
            .AsNoTracking()
            .Where(assignment => assignment.PlantId == plant.Id && assignment.UnassignedAt == null)
            .OrderByDescending(assignment => assignment.AssignedAt)
            .FirstOrDefaultAsync(cancellationToken);

        DateTimeOffset? sensorObservedAt = null;
        decimal? soilMoisture = null;
        decimal? lightPercent = null;
        decimal? temperatureC = null;

        if (activeAssignment is not null)
        {
            var deviceId = activeAssignment.DeviceId;
            var soilKey = $"soil_moisture_{activeAssignment.Channel + 1}";
            var latestReadings = await (
                from sensor in db.DeviceSensors.AsNoTracking()
                where sensor.DeviceId == deviceId && sensor.Enabled
                    && (sensor.MeasurementType != "soil_moisture" || sensor.SensorKey == soilKey)
                join reading in db.SensorReadings.AsNoTracking() on sensor.Id equals reading.DeviceSensorId
                where reading.Quality == "valid" && reading.ObservedAt >= sensorSince
                    && reading.ObservedAt >= activeAssignment.AssignedAt
                orderby reading.ObservedAt descending
                select new
                {
                    sensor.MeasurementType,
                    reading.Value,
                    reading.ObservedAt
                }
            ).Take(20).ToListAsync(cancellationToken);

            foreach (var reading in latestReadings)
            {
                sensorObservedAt ??= reading.ObservedAt;
                switch (reading.MeasurementType)
                {
                    case "soil_moisture" when !soilMoisture.HasValue:
                        soilMoisture = reading.Value;
                        break;
                    case "light_percent" when !lightPercent.HasValue:
                        lightPercent = reading.Value;
                        break;
                    case "ambient_temp_c" when !temperatureC.HasValue:
                        temperatureC = reading.Value;
                        break;
                }
            }
        }

        return new PlantEvaluationContextSourceData(
            areaName,
            careEvents,
            assessments,
            feedbacks,
            ratedAiRuns,
            observations,
            sensorObservedAt,
            soilMoisture,
            lightPercent,
            temperatureC);
    }
}

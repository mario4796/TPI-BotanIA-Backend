using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Climate.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantEvaluationContextBuilder(
    IPlantEvaluationContextRepository repository,
    IWeatherService? weatherService = null,
    TimeProvider? timeProvider = null) : IPlantEvaluationContextBuilder
{
    public const string CurrentContextVersion = "v1";
    public const string CurrentPromptVersion = "follow-up-contextual-v1";
    private const int WindowDays = 30;
    private const int SensorFreshnessHours = 24;
    private const int MaxCareEvents = 5;
    private const int MaxAssessments = 3;
    private const int MaxFeedbackItems = 5;
    private const int MaxJsonLength = 8_000;
    private const int MaxCommentLength = 500;
    private const int MaxSummaryLength = 240;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public async Task<PlantEvaluationContextDto> BuildAsync(
        Plant plant,
        Species? species,
        PlantPhoto referencePhoto,
        DateTimeOffset currentPhotoDate,
        CancellationToken cancellationToken = default)
    {
        var now = (timeProvider ?? TimeProvider.System).GetUtcNow();
        var since = now.AddDays(-WindowDays);
        var sensorSince = now.AddHours(-SensorFreshnessHours);

        var source = await repository.GetPlantContextSourceDataAsync(
            plant,
            since,
            sensorSince,
            cancellationToken);

        var weather = await TryGetWeatherAsync(plant.LocationId, cancellationToken);
        var careItems = source.RecentCareEvents
            .OrderByDescending(x => x.OccurredAt)
            .ThenByDescending(x => x.Id)
            .Take(MaxCareEvents)
            .Select(x => new PlantCareContextItemDto(
                x.Id,
                x.OccurredAt,
                x.CareType,
                x.Amount,
                x.Unit,
                Truncate(x.Notes, MaxCommentLength),
                x.Source))
            .ToList();

        var assessmentItems = source.PreviousAssessments
            .Where(x => !string.Equals(x.TriggerCode, "registration", StringComparison.Ordinal)
                && !string.Equals(x.HealthStatus, "unknown", StringComparison.Ordinal))
            .OrderByDescending(x => x.AssessedAt)
            .ThenByDescending(x => x.Id)
            .Take(MaxAssessments)
            .Select(x => new PlantAssessmentContextItemDto(
                x.Id,
                x.AssessedAt,
                x.HealthStatus,
                Truncate(x.Summary, MaxSummaryLength) ?? string.Empty,
                x.Source))
            .ToList();

        var feedbackItems = BuildFeedbackItems(plant, source);
        var sensor = source.SoilMoisturePercent.HasValue
            || source.LightPercent.HasValue
            || source.TemperatureC.HasValue
            ? new PlantSensorContextDto(
                source.SensorObservedAt,
                source.SoilMoisturePercent,
                source.LightPercent,
                source.TemperatureC)
            : null;

        var referenceDate = referencePhoto.CapturedAt ?? referencePhoto.CreatedAt;
        var referenceDateSource = referencePhoto.CapturedAt.HasValue ? "captured_at" : "created_at";
        var speciesUncertain = !plant.SpeciesId.HasValue || string.IsNullOrWhiteSpace(species?.ScientificName);

        var omittedItems = new List<string>();
        string canonicalJson;

        while (true)
        {
            var payload = new
            {
                contextVersion = CurrentContextVersion,
                plant = new
                {
                    plantId = plant.Id,
                    locationId = plant.LocationId,
                    areaId = plant.LocationAreaId,
                    areaName = source.AreaName,
                    name = plant.Name,
                    commonName = species?.CommonName,
                    scientificName = species?.ScientificName,
                    speciesUncertain,
                    lifecycleStage = plant.LifecycleStage,
                    environment = plant.Environment,
                    potType = plant.PotType,
                    potVolumeLiters = plant.PotVolumeLiters
                },
                photos = new
                {
                    referencePhotoDate = referenceDate,
                    referencePhotoDateSource = referenceDateSource,
                    currentPhotoDate
                },
                recentCareEvents = careItems,
                previousAssessments = assessmentItems,
                relevantFeedbacks = feedbackItems,
                sensor,
                weather
            };

            canonicalJson = JsonSerializer.Serialize(payload, SerializerOptions);
            if (canonicalJson.Length <= MaxJsonLength)
            {
                break;
            }

            if (feedbackItems.Count > 0)
            {
                var dropped = feedbackItems[^1];
                feedbackItems.RemoveAt(feedbackItems.Count - 1);
                omittedItems.Add($"feedback:{dropped.Id}");
                continue;
            }

            if (assessmentItems.Count > 0)
            {
                var dropped = assessmentItems[^1];
                assessmentItems.RemoveAt(assessmentItems.Count - 1);
                omittedItems.Add($"assessment:{dropped.Id}");
                continue;
            }

            if (careItems.Count > 0)
            {
                var dropped = careItems[^1];
                careItems.RemoveAt(careItems.Count - 1);
                omittedItems.Add($"care:{dropped.Id}");
                continue;
            }

            break;
        }

        var contextHash = ComputeHash($"{CurrentPromptVersion}|{CurrentContextVersion}|{canonicalJson}");
        var structuredFeedbackIds = feedbackItems
            .Where(x => x.SourceKind == "evaluation_feedback")
            .Select(x => x.Id)
            .ToArray();
        var observationIds = feedbackItems
            .Where(x => x.SourceKind == "plant_observation")
            .Select(x => x.Id)
            .ToArray();
        var gardenGeneralCount = feedbackItems.Count(x => x.Scope == "garden_general");

        var metadata = new EvaluationContextUsedDto(
            InvokedAi: true,
            ContextVersion: CurrentContextVersion,
            PromptVersion: CurrentPromptVersion,
            WindowDays: WindowDays,
            CareEventsCount: careItems.Count,
            PreviousAssessmentsCount: assessmentItems.Count,
            FeedbacksCount: structuredFeedbackIds.Length,
            ObservationsCount: observationIds.Length,
            GardenGeneralFeedbacksCount: gardenGeneralCount,
            IncludedSensor: sensor is not null,
            IncludedWeather: weather.Available,
            CareEventIds: careItems.Select(x => x.Id).ToArray(),
            AssessmentIds: assessmentItems.Select(x => x.Id).ToArray(),
            FeedbackIds: structuredFeedbackIds,
            ObservationIds: observationIds,
            OmittedItems: omittedItems);

        return new PlantEvaluationContextDto(
            CurrentContextVersion,
            CurrentPromptVersion,
            now,
            plant.Id,
            plant.LocationId,
            plant.LocationAreaId,
            source.AreaName,
            plant.Name,
            species?.CommonName,
            species?.ScientificName,
            speciesUncertain,
            plant.LifecycleStage,
            plant.Environment,
            plant.PotType,
            plant.PotVolumeLiters,
            referenceDate,
            referenceDateSource,
            currentPhotoDate,
            careItems,
            assessmentItems,
            feedbackItems,
            sensor,
            weather,
            canonicalJson,
            contextHash,
            metadata);
    }

    private async Task<PlantWeatherContextDto> TryGetWeatherAsync(
        Guid locationId,
        CancellationToken cancellationToken)
    {
        if (weatherService is null || locationId == Guid.Empty)
        {
            return new PlantWeatherContextDto(false, null, null, null, null, null, "Integración de clima no disponible.");
        }

        try
        {
            var weather = await weatherService.GetByLocationIdAsync(locationId, cancellationToken);
            return new PlantWeatherContextDto(
                Available: true,
                ObservedAt: weather.Current.ObservedAt,
                Condition: weather.Current.Description,
                TemperatureC: weather.Current.TemperatureCelsius,
                HumidityPercent: weather.Current.HumidityPercent,
                RainLastHourMm: weather.Current.RainLastHourMm);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return new PlantWeatherContextDto(false, null, null, null, null, null, "No se pudo consultar el clima externo.");
        }
    }

    private static List<PlantFeedbackContextItemDto> BuildFeedbackItems(
        Plant plant,
        PlantEvaluationContextSourceData source)
    {
        var items = new List<PlantFeedbackContextItemDto>();

        foreach (var feedback in source.RecentFeedbacks)
        {
            var scope = feedback.PlantId == plant.Id
                ? "plant"
                : feedback.PlantId is null && feedback.LocationId == plant.LocationId
                    ? "garden_general"
                    : null;
            if (scope is null)
            {
                continue;
            }

            source.RatedAiRuns.TryGetValue(feedback.EvaluationId, out var run);
            items.Add(new PlantFeedbackContextItemDto(
                feedback.Id,
                "evaluation_feedback",
                scope,
                feedback.UpdatedAt,
                feedback.Usefulness,
                feedback.ActionTaken,
                Truncate(feedback.Observation, MaxCommentLength),
                ExtractAdviceSummary(run?.ValidatedResult)));
        }

        foreach (var note in source.RecentObservations)
        {
            items.Add(new PlantFeedbackContextItemDto(
                note.Id,
                "plant_observation",
                "plant",
                note.CreatedAt,
                null,
                null,
                Truncate(note.Note, MaxCommentLength),
                null));
        }

        return items
            .OrderByDescending(x => x.RecordedAt)
            .ThenByDescending(x => x.Id)
            .Take(MaxFeedbackItems)
            .ToList();
    }

    private static string? ExtractAdviceSummary(JsonDocument? document)
    {
        if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var root = document.RootElement;
        if (TryGetPropertyIgnoreCase(root, "recommendations", out var recs)
            && recs.ValueKind == JsonValueKind.Array
            && recs.GetArrayLength() > 0)
        {
            var first = recs[0].GetString();
            if (!string.IsNullOrWhiteSpace(first))
            {
                return Truncate(first, MaxSummaryLength);
            }
        }

        if (TryGetPropertyIgnoreCase(root, "summary", out var summary)
            && summary.ValueKind == JsonValueKind.String)
        {
            return Truncate(summary.GetString(), MaxSummaryLength);
        }

        return null;
    }

    private static bool TryGetPropertyIgnoreCase(
        JsonElement element,
        string name,
        out JsonElement value)
    {
        foreach (var prop in element.EnumerateObject())
        {
            if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = prop.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength].TrimEnd();
    }

    private static string ComputeHash(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }
}

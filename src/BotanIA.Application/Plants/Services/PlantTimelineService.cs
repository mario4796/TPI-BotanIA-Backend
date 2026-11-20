using System.Globalization;
using System.Text.Json;
using BotanIA.Application.Guidance.Services;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantTimelineService(
    IPlantTimelineRepository repository,
    IUnitOfWork unitOfWork) : IPlantTimelineService
{
    public async Task<PlantTimelineDto?> GetAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await repository.GetOwnedPlantAsync(plantId, userId, cancellationToken);
        if (plant is null)
            return null;

        await EnsureRegistrationAsync(plant, cancellationToken);

        var data = await repository.GetSourceDataAsync(plant, cancellationToken);
        var profile = data.Photos.FirstOrDefault(photo => photo.Kind == "profile")
            ?? data.Photos.FirstOrDefault();

        var header = new PlantTimelinePlantDto(
            plant.Name,
            data.ScientificName ?? data.CommonName ?? plant.Name,
            profile?.StorageKey,
            profile?.AltText ?? plant.Name,
            "HISTORIAL",
            LocationLabel(data.AreaName, data.LocationName, plant.PotType),
            $"/ficha/{plant.Id}");

        var feedbacksByEvaluationId = (data.Feedbacks ?? [])
            .GroupBy(feedback => feedback.EvaluationId)
            .ToDictionary(group => group.Key, group => group.OrderByDescending(f => f.UpdatedAt).First());

        var assessmentMilestones = data.Assessments.Select(assessment =>
        {
            var photo = PhotoFor(assessment, data.Photos);
            var linked = data.Recommendations
                .Where(recommendation => recommendation.HealthAssessmentId == assessment.Id)
                .ToList();
            var band = PlantTimelineRules.Band(assessment.HealthStatus);
            var feedback = assessment.AiRunId is Guid aiRunId
                && feedbacksByEvaluationId.TryGetValue(aiRunId, out var foundFeedback)
                    ? EvaluationFeedbackService.ToDto(foundFeedback)
                    : null;

            var run = assessment.AiRunId is Guid runId
                ? data.AiRuns.FirstOrDefault(item => item.Id == runId)
                : null;
            var contextualSummary = ReadContextualSummary(run?.ValidatedResult);
            var contextualRecommendations = ReadContextualRecommendations(run?.ValidatedResult);
            var contextUsed = ReadContextUsed(run?.ValidatedResult);

            return new PlantTimelineMilestoneDto(
                assessment.Id,
                assessment.AssessedAt,
                band,
                $"{Tone(band)} ({assessment.ConditionLabel ?? FallbackLabel(assessment.HealthStatus)})",
                SourceLabel(assessment),
                ActionBadge(assessment, linked),
                band == "healthy" ? "Óptimo" : null,
                assessment.Summary,
                Protocol(assessment, linked, data.AiRuns),
                photo is not null,
                photo?.StorageKey,
                photo is null ? null : assessment.Summary,
                Telemetry(assessment),
                data.Observations
                    .Where(note => note.HealthAssessmentId == assessment.Id)
                    .Select(note => new PlantTimelineObservationDto(
                        note.Id,
                        FormatAuthor(note.AuthorDisplayName),
                        note.CreatedAt,
                        note.Note))
                    .ToArray(),
                Placeholder(band),
                assessment.AiRunId,
                feedback,
                contextualSummary,
                contextualRecommendations,
                contextUsed);
        });

        var careMilestones = BuildCareAndTaskMilestones(
            data.CareEvents ?? [],
            data.CompletedTasks ?? []);

        var milestones = assessmentMilestones
            .Concat(careMilestones)
            .OrderByDescending(milestone => milestone.OccurredAt)
            .ThenByDescending(milestone => milestone.Id)
            .ToArray();

        return new PlantTimelineDto(header, milestones);
    }

    public async Task<PlantTimelineObservationDto?> AddObservationAsync(
        Guid plantId,
        Guid assessmentId,
        Guid userId,
        string text,
        CancellationToken cancellationToken = default)
    {
        var exists = await repository.AssessmentExistsForOwnedPlantAsync(
            plantId, assessmentId, userId, cancellationToken);
        if (!exists)
            return null;

        var author = await repository.GetUserDisplayNameAsync(userId, cancellationToken);
        var note = new PlantObservation
        {
            PlantId = plantId,
            HealthAssessmentId = assessmentId,
            AuthorUserId = userId,
            Note = text.Trim(),
            CreatedAt = DateTimeOffset.UtcNow
        };

        await repository.AddObservationAsync(note, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new PlantTimelineObservationDto(
            note.Id,
            FormatAuthor(author),
            note.CreatedAt,
            note.Note);
    }

    private async Task EnsureRegistrationAsync(Plant plant, CancellationToken cancellationToken)
    {
        if (await repository.HasRegistrationAssessmentAsync(plant.Id, cancellationToken))
            return;

        var profile = await repository.GetLatestActiveProfilePhotoAsync(plant.Id, cancellationToken);
        var registeredStatus = profile?.HealthStatus;

        var assessment = new HealthAssessment
        {
            PlantId = plant.Id,
            PhotoId = profile?.Id,
            HealthStatus = registeredStatus is "healthy" or "stable" or "recovering" or "mild_stress" or "worsening" or "critical"
                ? registeredStatus
                : "healthy",
            Summary = profile?.HealthSummary ?? "Alta de la ficha. Se registró la planta en su ubicación actual.",
            Source = "human",
            ConditionLabel = "Registro inicial",
            TriggerCode = "registration",
            AssessedAt = plant.CreatedAt
        };

        await repository.TryAddRegistrationAssessmentAsync(assessment, cancellationToken);
    }

    private static string FormatAuthor(string? displayName) =>
        string.IsNullOrWhiteSpace(displayName) ? "Mi jardín" : displayName.Trim();

    private static PlantPhoto? PhotoFor(HealthAssessment assessment, IReadOnlyList<PlantPhoto> photos)
    {
        if (assessment.PhotoId is Guid photoId)
            return photos.FirstOrDefault(photo => photo.Id == photoId);
        return photos.FirstOrDefault(photo => photo.Kind == "diagnosis" && photo.CapturedAt == assessment.AssessedAt);
    }

    private static PlantTimelineProtocolDto? Protocol(
        HealthAssessment assessment,
        IReadOnlyList<Recommendation> recommendations,
        IReadOnlyList<AiRun> runs)
    {
        var recommendation = recommendations.FirstOrDefault(item => !string.IsNullOrWhiteSpace(item.Instructions));
        if (recommendation is not null)
            return new(recommendation.Reason, recommendation.Instructions!);

        var run = runs.FirstOrDefault(item => item.Id == assessment.AiRunId);
        var advice = FirstRecommendation(run?.ValidatedResult);
        return advice is null ? null : new(DefaultProtocolTitle(assessment.HealthStatus), advice);
    }

    private static string? FirstRecommendation(JsonDocument? document)
    {
        if (document is null)
            return null;
        var root = document.RootElement;
        if (!TryGetPropertyIgnoreCase(root, "recommendations", out var list))
            return null;
        if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0)
            return null;
        var text = list[0].GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? ReadContextualSummary(JsonDocument? document)
    {
        if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
            return null;
        if (!TryGetPropertyIgnoreCase(document.RootElement, "contextualSummary", out var value)
            || value.ValueKind != JsonValueKind.String)
            return null;
        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static IReadOnlyList<string>? ReadContextualRecommendations(JsonDocument? document)
    {
        if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
            return null;
        if (!TryGetPropertyIgnoreCase(document.RootElement, "contextualRecommendations", out var list)
            || list.ValueKind != JsonValueKind.Array)
            return null;
        var items = list.EnumerateArray()
            .Where(item => item.ValueKind == JsonValueKind.String)
            .Select(item => item.GetString()?.Trim())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item!)
            .ToArray();
        return items.Length == 0 ? null : items;
    }

    private static EvaluationContextUsedDto? ReadContextUsed(JsonDocument? document)
    {
        if (document is null || document.RootElement.ValueKind != JsonValueKind.Object)
            return null;
        if (!TryGetPropertyIgnoreCase(document.RootElement, "contextUsed", out var element)
            || element.ValueKind != JsonValueKind.Object)
            return null;
        try
        {
            return element.Deserialize<EvaluationContextUsedDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static PlantTimelineTelemetryDto? Telemetry(HealthAssessment assessment) =>
        assessment.SoilMoisture is null && assessment.LightPercent is null && assessment.TemperatureC is null
            ? null
            : new(assessment.SoilMoisture, assessment.LightPercent, assessment.TemperatureC);

    private static string? ActionBadge(HealthAssessment assessment, IReadOnlyList<Recommendation> recommendations)
    {
        if (recommendations.Count > 0)
        {
            var rescue = recommendations.Any(item => item.Priority == "urgent" || item.ActionType == "rescue");
            var label = rescue
                ? recommendations.Count == 1 ? "Acción de rescate" : "Acciones de rescate"
                : recommendations.Count == 1 ? "Alerta preventiva" : "Alertas preventivas";
            return $"{recommendations.Count} {label}";
        }

        return PlantTimelineRules.Band(assessment.HealthStatus) switch
        {
            "critical" when assessment.Source == "ai" => "1 Acción de rescate",
            "attention" when assessment.Source == "ai" => "1 Alerta preventiva",
            _ => null
        };
    }

    private static string SourceLabel(HealthAssessment assessment) => assessment.TriggerCode switch
    {
        "registration" => "Registro inicial",
        "sensor" => "Alerta automática",
        "photo_diagnosis" => "Diagnóstico por foto",
        _ => assessment.Source switch
        {
            "rule" => "Alerta automática",
            "ai" => "Diagnóstico por foto",
            _ => "Registro inicial"
        }
    };

    private static string Tone(string band) => band switch
    {
        "critical" => "Crítico",
        "attention" => "Atención",
        _ => "Saludable"
    };

    private static string FallbackLabel(string status) => status switch
    {
        "critical" => "Estado crítico",
        "worsening" => "Empeorando",
        "mild_stress" => "Estrés leve",
        "recovering" => "En recuperación",
        "stable" => "Estable",
        _ => "Estado inicial"
    };

    private static string DefaultProtocolTitle(string status) =>
        PlantTimelineRules.Band(status) == "critical" ? "Protocolo de recuperación" : "Alerta preventiva";

    private static string Placeholder(string band) => band switch
    {
        "critical" => "Registrar observación sobre este estado crítico...",
        "attention" => "Registrar observación sobre este estado...",
        _ => "Registrar observación sobre este estado saludable..."
    };

    private static readonly CultureInfo EsArCulture = CultureInfo.GetCultureInfo("es-AR");

    private static IEnumerable<PlantTimelineMilestoneDto> BuildCareAndTaskMilestones(
        IReadOnlyList<CareEvent> careEvents,
        IReadOnlyList<PlantTask> completedTasks)
    {
        var tasksByCareEventId = completedTasks
            .Where(task => task.CompletedByCareEventId.HasValue)
            .GroupBy(task => task.CompletedByCareEventId!.Value)
            .ToDictionary(group => group.Key, group => group.First());

        var careEventIds = careEvents.Select(care => care.Id).ToHashSet();

        foreach (var careEvent in careEvents)
        {
            tasksByCareEventId.TryGetValue(careEvent.Id, out var linkedTask);
            yield return ToCareMilestone(careEvent, linkedTask);
        }

        foreach (var task in completedTasks)
        {
            if (task.CompletedByCareEventId is Guid careId && careEventIds.Contains(careId))
                continue;

            yield return ToCompletedTaskMilestone(task);
        }
    }

    private static PlantTimelineMilestoneDto ToCareMilestone(CareEvent careEvent, PlantTask? linkedTask)
    {
        var amountLabel = careEvent.Amount.HasValue && !string.IsNullOrWhiteSpace(careEvent.Unit)
            ? $"{careEvent.Amount.Value.ToString("0.###", EsArCulture)} {careEvent.Unit.Trim()}"
            : null;

        var actionBadge = amountBadgeOrTask(amountLabel, linkedTask);
        var extraBadge = linkedTask is not null && amountLabel is not null
            ? "Tarea cumplida"
            : "Realizado";

        var protocol = linkedTask is not null && !string.IsNullOrWhiteSpace(linkedTask.Instructions)
            ? new PlantTimelineProtocolDto($"Tarea: {linkedTask.Title.Trim()}", linkedTask.Instructions.Trim())
            : null;

        return new PlantTimelineMilestoneDto(
            careEvent.Id,
            careEvent.OccurredAt,
            "healthy",
            $"Cuidado registrado ({CareTypeLabel(careEvent.CareType)})",
            CareSourceLabel(careEvent.Source),
            actionBadge,
            extraBadge,
            CareDescription(careEvent, linkedTask, amountLabel),
            protocol,
            HasPhoto: false,
            PhotoStorageKey: null,
            PhotoCaption: null,
            Telemetry: null,
            Observations: [],
            ObservationPlaceholder: string.Empty,
            EntryType: "care",
            CanAddObservation: false);

        static string? amountBadgeOrTask(string? amount, PlantTask? task) =>
            amount ?? (task is not null ? "Tarea cumplida" : null);
    }

    private static PlantTimelineMilestoneDto ToCompletedTaskMilestone(PlantTask task)
    {
        var protocol = !string.IsNullOrWhiteSpace(task.Instructions)
            ? new PlantTimelineProtocolDto("Indicaciones de la tarea", task.Instructions.Trim())
            : null;

        return new PlantTimelineMilestoneDto(
            task.Id,
            task.CompletedAt ?? task.UpdatedAt,
            "healthy",
            $"Tarea cumplida ({TaskActionLabel(task.ActionType)})",
            TaskSourceLabel(task.Source),
            TaskActionLabel(task.ActionType),
            "Cumplida",
            $"Se completó la tarea «{task.Title.Trim()}».",
            protocol,
            HasPhoto: false,
            PhotoStorageKey: null,
            PhotoCaption: null,
            Telemetry: null,
            Observations: [],
            ObservationPlaceholder: string.Empty,
            EntryType: "task",
            CanAddObservation: false);
    }

    private static string CareDescription(CareEvent careEvent, PlantTask? linkedTask, string? amountLabel)
    {
        var action = careEvent.CareType switch
        {
            "watering" => careEvent.Source == "device" ? "Se ejecutó un riego desde el dispositivo" : "Se registró un riego",
            "fertilizing" => "Se registró una fertilización",
            "pruning" => "Se registró una poda",
            "repotting" => "Se registró un trasplante",
            _ => $"Se registró un cuidado ({careEvent.CareType})"
        };

        var description = amountLabel is null ? $"{action}." : $"{action} de {amountLabel}.";

        if (linkedTask is not null)
            description = $"{description} Completó la tarea «{linkedTask.Title.Trim()}».";

        if (!string.IsNullOrWhiteSpace(careEvent.Notes))
            description = $"{description} Nota: {careEvent.Notes.Trim()}";

        return description;
    }

    private static string CareTypeLabel(string careType) => careType switch
    {
        "watering" => "Riego",
        "fertilizing" => "Fertilización",
        "pruning" => "Poda",
        "repotting" => "Trasplante",
        _ => careType
    };

    private static string CareSourceLabel(string source) => source switch
    {
        "device" => "Dispositivo IoT",
        "system" => "Sistema",
        _ => "Cuidado manual"
    };

    private static string TaskActionLabel(string actionType) => actionType switch
    {
        "diagnosis" => "Diagnóstico",
        "water" => "Riego",
        "fertilize" => "Fertilización",
        "climate" => "Clima",
        _ => actionType
    };

    private static string TaskSourceLabel(string source) => source switch
    {
        "recommendation" => "Recomendación",
        "rule" => "Alerta automática",
        _ => "Tarea programada"
    };

    private static string LocationLabel(string? area, string? location, string? pot)
    {
        var place = string.IsNullOrWhiteSpace(area) ? location : area;
        place = string.IsNullOrWhiteSpace(place) ? "Sin ubicación" : place.Trim();
        if (string.IsNullOrWhiteSpace(pot))
            return place;
        var potLabel = pot.Trim();
        if (!potLabel.StartsWith("En ", StringComparison.OrdinalIgnoreCase))
            potLabel = $"En {potLabel.ToLowerInvariant()}";
        return $"{place} · {potLabel}";
    }
}

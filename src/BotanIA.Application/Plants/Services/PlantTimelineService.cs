using System.Globalization;
using System.Text;
using System.Text.Json;
using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Services;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantTimelineService(
    IPlantTimelineRepository repository,
    IUnitOfWork unitOfWork,
    IPlantPhotoStorage? photoStorage = null,
    IPlantImageNormalizer? imageNormalizer = null,
    IPlantTimelinePdfExporter? pdfExporter = null,
    TimeProvider? timeProvider = null) : IPlantTimelineService
{
    private const int MaxPhotoBytes = 8 * 1024 * 1024;
    private const int PhotoLoadConcurrency = 4;
    private static readonly TimeSpan PhotoLoadTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeZoneInfo ArgentinaTimeZone = ResolveArgentinaTimeZone();

    public async Task<PlantTimelineDto?> GetAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await repository.GetOwnedPlantAsync(plantId, userId, cancellationToken);
        if (plant is null)
            return null;

        return await BuildTimelineAsync(plant, cancellationToken);
    }

    public async Task<PlantTimelinePdfExportResult> ExportPdfAsync(
        Guid plantId,
        Guid userId,
        string? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!PlantTimelinePdfFilterParser.TryParse(filter, out var parsedFilter))
        {
            return new PlantTimelinePdfExportResult(
                PlantTimelinePdfExportStatus.InvalidFilter,
                ErrorDetail: "El filtro indicado no es válido. Valores permitidos: all, care, critical, photos.");
        }

        if (pdfExporter is null)
            throw new InvalidOperationException("El exportador de PDF no está configurado.");

        var plant = await repository.GetOwnedPlantAsync(plantId, userId, cancellationToken);
        if (plant is null)
            return new PlantTimelinePdfExportResult(PlantTimelinePdfExportStatus.NotFound);

        if (plant.LifecycleStage is "seed" or "seedling")
        {
            return new PlantTimelinePdfExportResult(
                PlantTimelinePdfExportStatus.UnsupportedLifecycle,
                ErrorDetail: "La exportación en PDF está disponible solo para plantas.");
        }

        var timeline = await BuildTimelineAsync(plant, cancellationToken);
        var currentStatus = timeline.Milestones
            .FirstOrDefault(item => item.EntryType == "assessment")?.Status
            ?? timeline.Milestones.FirstOrDefault()?.Status;

        var filteredMilestones = FilterMilestones(timeline.Milestones, parsedFilter);
        var photosByKey = await LoadPhotosAsync(
            timeline.Plant.PhotoStorageKey,
            filteredMilestones,
            cancellationToken);

        var generatedAtLocal = ToArgentinaTime((timeProvider ?? TimeProvider.System).GetUtcNow());
        var pdfMilestones = filteredMilestones
            .Select(milestone => ToPdfMilestone(milestone, photosByKey))
            .ToArray();

        var assessmentCount = pdfMilestones.Count(item => item.EntryType == "assessment");
        var careAndTaskCount = pdfMilestones.Count(item => item.EntryType is "care" or "task");
        var observationCount = pdfMilestones.Sum(item => item.Observations.Count);

        byte[]? profilePhotoBytes = null;
        if (!string.IsNullOrWhiteSpace(timeline.Plant.PhotoStorageKey))
            photosByKey.TryGetValue(timeline.Plant.PhotoStorageKey, out profilePhotoBytes);

        var document = new PlantTimelinePdfDocument(
            timeline.Plant.Name,
            timeline.Plant.ScientificName,
            timeline.Plant.Location,
            currentStatus,
            profilePhotoBytes,
            PlantTimelinePdfFilterParser.Code(parsedFilter),
            PlantTimelinePdfFilterParser.Label(parsedFilter),
            generatedAtLocal,
            pdfMilestones.Length,
            assessmentCount,
            careAndTaskCount,
            observationCount,
            pdfMilestones);

        var pdfBytes = pdfExporter.Export(document);
        var fileName = BuildPdfFileName(timeline.Plant.Name, generatedAtLocal);
        return new PlantTimelinePdfExportResult(PlantTimelinePdfExportStatus.Success, pdfBytes, fileName);
    }

    private async Task<PlantTimelineDto> BuildTimelineAsync(
        Plant plant,
        CancellationToken cancellationToken)
    {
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
            data.CompletedTasks ?? [],
            data.PendingTasks ?? []);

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
        IReadOnlyList<PlantTask> completedTasks,
        IReadOnlyList<PlantTask> pendingTasks)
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

        foreach (var task in pendingTasks)
            yield return ToPendingTaskMilestone(task);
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

    private static PlantTimelineMilestoneDto ToPendingTaskMilestone(PlantTask task)
    {
        var protocol = !string.IsNullOrWhiteSpace(task.Instructions)
            ? new PlantTimelineProtocolDto("Indicaciones de la tarea", task.Instructions.Trim())
            : null;

        return new PlantTimelineMilestoneDto(
            task.Id,
            task.DueAt ?? task.CreatedAt,
            "healthy",
            $"Tarea programada ({TaskActionLabel(task.ActionType)})",
            TaskSourceLabel(task.Source),
            TaskActionLabel(task.ActionType),
            "Pendiente",
            $"La tarea «{task.Title.Trim()}» está pendiente.",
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
        "care" => "Cuidado diario",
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

    private static IReadOnlyList<PlantTimelineMilestoneDto> FilterMilestones(
        IReadOnlyList<PlantTimelineMilestoneDto> milestones,
        PlantTimelinePdfFilter filter) => filter switch
    {
        PlantTimelinePdfFilter.Care => milestones
            .Where(item => item.EntryType is "care" or "task")
            .ToArray(),
        PlantTimelinePdfFilter.Critical => milestones
            .Where(item => item.Status == "critical")
            .ToArray(),
        PlantTimelinePdfFilter.Photos => milestones
            .Where(item => item.HasPhoto)
            .ToArray(),
        _ => milestones
    };

    private async Task<IReadOnlyDictionary<string, byte[]>> LoadPhotosAsync(
        string? profileStorageKey,
        IReadOnlyList<PlantTimelineMilestoneDto> milestones,
        CancellationToken cancellationToken)
    {
        if (photoStorage is null)
            return new Dictionary<string, byte[]>(StringComparer.Ordinal);

        var keys = milestones
            .Where(item => item.HasPhoto && !string.IsNullOrWhiteSpace(item.PhotoStorageKey))
            .Select(item => item.PhotoStorageKey!)
            .Prepend(profileStorageKey ?? string.Empty)
            .Where(IsFetchableStorageKey)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (keys.Length == 0)
            return new Dictionary<string, byte[]>(StringComparer.Ordinal);

        using var throttle = new SemaphoreSlim(PhotoLoadConcurrency);
        var tasks = keys.Select(async key =>
        {
            await throttle.WaitAsync(cancellationToken);
            try
            {
                var bytes = await LoadSinglePhotoAsync(key, cancellationToken);
                return (key, bytes);
            }
            finally
            {
                throttle.Release();
            }
        });

        var loaded = await Task.WhenAll(tasks);
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var (key, bytes) in loaded)
        {
            if (bytes is { Length: > 0 })
                result[key] = bytes;
        }

        return result;
    }

    private async Task<byte[]?> LoadSinglePhotoAsync(string storageKey, CancellationToken cancellationToken)
    {
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(PhotoLoadTimeout);

        try
        {
            await using var rawStream = await photoStorage!.OpenReadAsync(storageKey, timeoutCts.Token);
            if (imageNormalizer is not null)
            {
                await using var normalized = await imageNormalizer.NormalizeAsync(rawStream, timeoutCts.Token);
                return await ReadBoundedAsync(normalized, MaxPhotoBytes, timeoutCts.Token);
            }

            return await ReadBoundedAsync(rawStream, MaxPhotoBytes, timeoutCts.Token);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]?> ReadBoundedAsync(
        Stream stream,
        int maxBytes,
        CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        var buffer = new byte[16 * 1024];
        var totalRead = 0;

        while (true)
        {
            var read = await stream.ReadAsync(buffer, cancellationToken);
            if (read == 0)
                return memory.ToArray();

            totalRead += read;
            if (totalRead > maxBytes)
                return null;

            memory.Write(buffer, 0, read);
        }
    }

    private static bool IsFetchableStorageKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        var trimmed = value.Trim();
        return !trimmed.StartsWith("demo/", StringComparison.OrdinalIgnoreCase)
            && !trimmed.StartsWith("/", StringComparison.Ordinal);
    }

    private static PlantTimelinePdfMilestone ToPdfMilestone(
        PlantTimelineMilestoneDto milestone,
        IReadOnlyDictionary<string, byte[]> photosByKey)
    {
        byte[]? photoBytes = null;
        if (milestone.HasPhoto && !string.IsNullOrWhiteSpace(milestone.PhotoStorageKey))
            photosByKey.TryGetValue(milestone.PhotoStorageKey, out photoBytes);

        var observations = milestone.Observations
            .Select(note => new PlantTimelinePdfObservation(
                note.Author,
                ToArgentinaTime(note.CreatedAt),
                note.Text))
            .ToArray();

        return new PlantTimelinePdfMilestone(
            milestone.Id,
            ToArgentinaTime(milestone.OccurredAt),
            milestone.EntryType,
            milestone.Status,
            milestone.Title,
            milestone.Source,
            milestone.ActionBadge,
            milestone.ExtraBadge,
            milestone.Description,
            milestone.Protocol,
            photoBytes,
            milestone.PhotoCaption,
            milestone.Telemetry,
            observations,
            milestone.ContextualSummary,
            milestone.ContextualRecommendations,
            FormatFeedbackSummary(milestone.Feedback));
    }

    private static string? FormatFeedbackSummary(EvaluationFeedbackDto? feedback)
    {
        if (feedback is null)
            return null;

        var parts = new List<string>();
        var usefulness = feedback.Usefulness switch
        {
            "useful" => "Útil",
            "partially_useful" => "Parcialmente útil",
            "not_useful" => "Poco útil",
            _ => feedback.Usefulness
        };
        if (!string.IsNullOrWhiteSpace(usefulness))
            parts.Add($"Utilidad: {usefulness}");

        var action = feedback.ActionTaken switch
        {
            "all" => "Se aplicaron todas las sugerencias",
            "some" => "Se aplicaron algunas sugerencias",
            "none" => "No se aplicaron sugerencias",
            _ => feedback.ActionTaken
        };
        if (!string.IsNullOrWhiteSpace(action))
            parts.Add(action);

        if (!string.IsNullOrWhiteSpace(feedback.Observation))
            parts.Add($"Comentario: {feedback.Observation.Trim()}");

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private static DateTimeOffset ToArgentinaTime(DateTimeOffset utcOrOffset) =>
        TimeZoneInfo.ConvertTime(utcOrOffset, ArgentinaTimeZone);

    private static TimeZoneInfo ResolveArgentinaTimeZone()
    {
        foreach (var id in new[] { "America/Argentina/Buenos_Aires", "Argentina Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var tz))
                return tz;
        }

        return TimeZoneInfo.CreateCustomTimeZone("ART", TimeSpan.FromHours(-3), "Argentina", "Argentina");
    }

    private static string BuildPdfFileName(string plantName, DateTimeOffset generatedAt)
    {
        var normalized = plantName.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        var previousDash = false;

        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;

            var lower = char.ToLowerInvariant(ch);
            if (lower is (>= 'a' and <= 'z') or (>= '0' and <= '9'))
            {
                builder.Append(lower);
                previousDash = false;
            }
            else if (!previousDash && builder.Length > 0)
            {
                builder.Append('-');
                previousDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        if (string.IsNullOrEmpty(slug))
            slug = "planta";

        return $"botania-historial-{slug}-{generatedAt:yyyyMMdd}.pdf";
    }
}

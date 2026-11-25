using System.Text.Json;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Constants;
using BotanIA.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantDiagnosisService : IPlantDiagnosisService
{
    private readonly IPlantRepository _plantRepository;
    private readonly ISpeciesRepository _speciesRepository;
    private readonly IPlantPhotoRepository _plantPhotoRepository;
    private readonly IPlantPhotoStorage _plantPhotoStorage;
    private readonly IAiRunRepository _aiRunRepository;
    private readonly IHealthAssessmentRepository _healthAssessmentRepository;
    private readonly IPlantImageAnalyzer _plantImageAnalyzer;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPlantEvaluationContextBuilder? _contextBuilder;
    private readonly IOutbreakEvaluationService? _outbreakEvaluationService;
    private readonly ILogger<PlantDiagnosisService>? _logger;
    private readonly IPlanEntitlementService? _planEntitlements;

    public PlantDiagnosisService(
        IPlantRepository plantRepository,
        ISpeciesRepository speciesRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IAiRunRepository aiRunRepository,
        IHealthAssessmentRepository healthAssessmentRepository,
        IPlantImageAnalyzer plantImageAnalyzer,
        IUnitOfWork unitOfWork,
        IPlantEvaluationContextBuilder? contextBuilder = null,
        IOutbreakEvaluationService? outbreakEvaluationService = null,
        ILogger<PlantDiagnosisService>? logger = null,
        IPlanEntitlementService? planEntitlements = null)
    {
        _plantRepository = plantRepository;
        _speciesRepository = speciesRepository;
        _plantPhotoRepository = plantPhotoRepository;
        _plantPhotoStorage = plantPhotoStorage;
        _aiRunRepository = aiRunRepository;
        _healthAssessmentRepository = healthAssessmentRepository;
        _plantImageAnalyzer = plantImageAnalyzer;
        _unitOfWork = unitOfWork;
        _contextBuilder = contextBuilder;
        _outbreakEvaluationService = outbreakEvaluationService;
        _logger = logger;
        _planEntitlements = planEntitlements;
    }

    public async Task<PlantComparisonDiagnosisDto?> DiagnoseByPhotoComparisonAsync(
        Guid plantId,
        Guid userId,
        Stream currentPhoto,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var referencePhoto = await _plantPhotoRepository.GetComparisonReferencePhotoAsync(plantId, cancellationToken);
        if (referencePhoto is null || referencePhoto.ArchivedAt is not null)
        {
            throw new InvalidOperationException("La planta no tiene una foto activa guardada para comparar.");
        }

        if (_planEntitlements is not null)
        {
            await _planEntitlements.EnsureCanRunHealthScanAsync(userId, plantId, cancellationToken);
        }

        await using var originalStream = await _plantPhotoStorage.OpenReadAsync(
            referencePhoto.StorageKey,
            cancellationToken);
        using var originalImage = new MemoryStream();
        await originalStream.CopyToAsync(originalImage, cancellationToken);
        originalImage.Position = 0;
        using var currentImage = new MemoryStream();
        await currentPhoto.CopyToAsync(currentImage, cancellationToken);
        currentImage.Position = 0;

        var assessedAt = DateTimeOffset.UtcNow;
        var imagesIdentical = ImagesAreIdentical(originalImage, currentImage);
        PlantEvaluationContextDto? evaluationContext = null;
        Species? species = null;

        PlantComparisonDiagnosisDto result;
        if (imagesIdentical)
        {
            result = new PlantComparisonDiagnosisDto(
                "unknown",
                1m,
                "Las fotos son idénticas; no hay cambios visuales que comparar.",
                [],
                [],
                ["Tomá una foto nueva desde otro ángulo o con cambios visibles para evaluar la evolución."],
                assessedAt,
                string.Empty,
                string.Empty,
                DateTimeOffset.MinValue,
                string.Empty,
                ContextUsed: _contextBuilder is null
                    ? null
                    : new EvaluationContextUsedDto(
                        InvokedAi: false,
                        ContextVersion: PlantEvaluationContextBuilder.CurrentContextVersion,
                        PromptVersion: PlantEvaluationContextBuilder.CurrentPromptVersion,
                        WindowDays: 30,
                        CareEventsCount: 0,
                        PreviousAssessmentsCount: 0,
                        FeedbacksCount: 0,
                        ObservationsCount: 0,
                        GardenGeneralFeedbacksCount: 0,
                        IncludedSensor: false,
                        IncludedWeather: false,
                        CareEventIds: [],
                        AssessmentIds: [],
                        FeedbackIds: [],
                        ObservationIds: [],
                        OmittedItems: []));
        }
        else
        {
            species = plant.SpeciesId is { } speciesId
                ? await _speciesRepository.GetByIdAsync(speciesId, cancellationToken)
                : null;

            if (_contextBuilder is not null)
            {
                evaluationContext = await _contextBuilder.BuildAsync(
                    plant,
                    species,
                    referencePhoto,
                    assessedAt,
                    cancellationToken);
            }

            result = await AnalyzePhotoComparisonAsync(
                plant,
                species,
                referencePhoto,
                originalImage,
                currentImage,
                contentType,
                evaluationContext,
                cancellationToken);
        }

        var normalizedCondition = PlantConditionCatalog.TryGet(result.ConditionCode, out var matchedCondition)
            ? matchedCondition
            : null;
        var persistedAt = DateTimeOffset.UtcNow;
        var assessedResult = result with
        {
            AssessedAt = persistedAt,
            ReferencePhotoStorageKey = referencePhoto.StorageKey,
            ReferencePhotoKind = referencePhoto.Kind,
            ReferencePhotoCapturedAt = referencePhoto.CapturedAt ?? referencePhoto.CreatedAt,
            ConditionCode = normalizedCondition?.Code,
            ConditionName = normalizedCondition?.DisplayName
        };

        string? storedPhotoKey = null;
        HealthAssessment healthAssessment;
        try
        {
            currentImage.Position = 0;
            storedPhotoKey = await _plantPhotoStorage.SaveAsync(
                currentImage,
                contentType,
                cancellationToken);
            var aiRun = new AiRun
            {
                PlantId = plant.Id,
                LocationId = plant.LocationId == Guid.Empty ? null : plant.LocationId,
                Purpose = "follow_up",
                Provider = "LM Studio",
                Model = "LM Studio vision model",
                Status = "completed",
                Confidence = result.Confidence,
                ContextSnapshotJson = evaluationContext is null
                    ? null
                    : JsonDocument.Parse(evaluationContext.CanonicalJson),
                ContextHash = evaluationContext?.ContextHash,
                PromptVersion = evaluationContext?.PromptVersion,
                ContextVersion = evaluationContext?.ContextVersion,
                CompletedAt = persistedAt
            };
            assessedResult = assessedResult with
            {
                CurrentPhotoStorageKey = storedPhotoKey,
                EvaluationId = aiRun.Id,
                ContextUsed = assessedResult.ContextUsed ?? evaluationContext?.Metadata
            };
            aiRun.ValidatedResult = JsonSerializer.SerializeToDocument(assessedResult);
            var diagnosisPhoto = new PlantPhoto
            {
                PlantId = plant.Id,
                StorageKey = storedPhotoKey,
                Kind = "diagnosis",
                AltText = $"Foto para seguimiento de {plant.Name}",
                CapturedAt = persistedAt,
                CreatedAt = persistedAt,
                HealthStatus = result.HealthStatus,
                HealthSummary = result.Summary
            };
            healthAssessment = new HealthAssessment
            {
                PlantId = plant.Id,
                AiRunId = aiRun.Id,
                PhotoId = diagnosisPhoto.Id,
                HealthStatus = result.HealthStatus,
                Summary = result.Summary,
                Source = "ai",
                Confidence = result.Confidence,
                AssessedAt = persistedAt,
                ConditionLabel = ConditionLabelFor(result.HealthStatus),
                ConditionCode = normalizedCondition?.Code,
                TriggerCode = "photo_diagnosis"
            };
            await _plantPhotoRepository.AddAsync(diagnosisPhoto, cancellationToken);
            await _aiRunRepository.AddAsync(aiRun, cancellationToken);
            await _healthAssessmentRepository.AddAsync(healthAssessment, cancellationToken);
            if (!imagesIdentical && _planEntitlements is not null)
            {
                await _planEntitlements.EnsureCanRunHealthScanAsync(userId, plantId, cancellationToken);
                await _planEntitlements.RecordHealthScanUsageAsync(userId, plantId, persistedAt, cancellationToken);
            }
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            if (storedPhotoKey is not null)
            {
                await _plantPhotoStorage.DeleteAsync(storedPhotoKey, CancellationToken.None);
            }

            throw;
        }

        if (!imagesIdentical
            && _outbreakEvaluationService is not null
            && normalizedCondition is { IsOutbreakEligible: true })
        {
            try
            {
                await _outbreakEvaluationService.EvaluateAfterDiagnosisAsync(
                    plant,
                    species,
                    healthAssessment,
                    cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(
                    ex,
                    "No se pudo evaluar posibles focos de infección tras el diagnóstico de la planta {PlantId}.",
                    plant.Id);
            }
        }

        return assessedResult;
    }

    private Task<PlantComparisonDiagnosisDto> AnalyzePhotoComparisonAsync(
        Plant plant,
        Species? species,
        PlantPhoto referencePhoto,
        Stream originalImage,
        Stream currentImage,
        string currentContentType,
        PlantEvaluationContextDto? context,
        CancellationToken cancellationToken)
    {
        originalImage.Position = 0;
        currentImage.Position = 0;
        if (context is null)
        {
            return _plantImageAnalyzer.ComparePlantPhotosAsync(
                originalImage,
                GetImageContentType(referencePhoto.StorageKey),
                currentImage,
                currentContentType,
                plant.Name,
                species?.ScientificName ?? string.Empty,
                cancellationToken);
        }

        return _plantImageAnalyzer.ComparePlantPhotosAsync(
            originalImage,
            GetImageContentType(referencePhoto.StorageKey),
            currentImage,
            currentContentType,
            plant.Name,
            species?.ScientificName ?? string.Empty,
            context,
            cancellationToken);
    }

    private static bool ImagesAreIdentical(MemoryStream first, MemoryStream second) =>
        first.Length == second.Length
        && first.GetBuffer().AsSpan(0, checked((int)first.Length))
            .SequenceEqual(second.GetBuffer().AsSpan(0, checked((int)second.Length)));

    private static string ConditionLabelFor(string status) => status switch
    {
        "critical" => "Estado crítico",
        "worsening" => "Empeorando",
        "mild_stress" => "Estrés leve",
        "recovering" => "En recuperación",
        "stable" => "Estable",
        "healthy" => "Saludable",
        _ => "Sin cambios visibles"
    };

    private static string GetImageContentType(string storageKey) =>
        Path.GetExtension(storageKey).ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            _ => throw new InvalidOperationException("El formato de la foto original no es compatible para el diagnóstico.")
        };
}

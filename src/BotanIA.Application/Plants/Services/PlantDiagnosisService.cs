using System.Text.Json;
using BotanIA.Application.Guidance.Interfaces;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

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

    public PlantDiagnosisService(
        IPlantRepository plantRepository,
        ISpeciesRepository speciesRepository,
        IPlantPhotoRepository plantPhotoRepository,
        IPlantPhotoStorage plantPhotoStorage,
        IAiRunRepository aiRunRepository,
        IHealthAssessmentRepository healthAssessmentRepository,
        IPlantImageAnalyzer plantImageAnalyzer,
        IUnitOfWork unitOfWork)
    {
        _plantRepository = plantRepository;
        _speciesRepository = speciesRepository;
        _plantPhotoRepository = plantPhotoRepository;
        _plantPhotoStorage = plantPhotoStorage;
        _aiRunRepository = aiRunRepository;
        _healthAssessmentRepository = healthAssessmentRepository;
        _plantImageAnalyzer = plantImageAnalyzer;
        _unitOfWork = unitOfWork;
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

        await using var originalStream = await _plantPhotoStorage.OpenReadAsync(
            referencePhoto.StorageKey,
            cancellationToken);
        using var originalImage = new MemoryStream();
        await originalStream.CopyToAsync(originalImage, cancellationToken);
        originalImage.Position = 0;
        using var currentImage = new MemoryStream();
        await currentPhoto.CopyToAsync(currentImage, cancellationToken);
        currentImage.Position = 0;

        var result = ImagesAreIdentical(originalImage, currentImage)
            ? new PlantComparisonDiagnosisDto(
                "unknown",
                1m,
                "Las fotos son idénticas; no hay cambios visuales que comparar.",
                [],
                [],
                ["Tomá una foto nueva desde otro ángulo o con cambios visibles para evaluar la evolución."],
                DateTimeOffset.UtcNow,
                string.Empty,
                string.Empty,
                DateTimeOffset.MinValue,
                string.Empty)
            : await AnalyzePhotoComparisonAsync(
                plant,
                referencePhoto,
                originalImage,
                currentImage,
                contentType,
                cancellationToken);

        var assessedAt = DateTimeOffset.UtcNow;
        var assessedResult = result with
        {
            AssessedAt = assessedAt,
            ReferencePhotoStorageKey = referencePhoto.StorageKey,
            ReferencePhotoKind = referencePhoto.Kind,
            ReferencePhotoCapturedAt = referencePhoto.CapturedAt ?? referencePhoto.CreatedAt
        };

        string? storedPhotoKey = null;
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
                CompletedAt = assessedAt
            };
            assessedResult = assessedResult with
            {
                CurrentPhotoStorageKey = storedPhotoKey,
                EvaluationId = aiRun.Id
            };
            aiRun.ValidatedResult = JsonSerializer.SerializeToDocument(assessedResult);
            var diagnosisPhoto = new PlantPhoto
            {
                PlantId = plant.Id,
                StorageKey = storedPhotoKey,
                Kind = "diagnosis",
                AltText = $"Foto para seguimiento de {plant.Name}",
                CapturedAt = assessedAt,
                CreatedAt = assessedAt,
                HealthStatus = result.HealthStatus,
                HealthSummary = result.Summary
            };
            var healthAssessment = new HealthAssessment
            {
                PlantId = plant.Id,
                AiRunId = aiRun.Id,
                PhotoId = diagnosisPhoto.Id,
                HealthStatus = result.HealthStatus,
                Summary = result.Summary,
                Source = "ai",
                Confidence = result.Confidence,
                AssessedAt = assessedAt,
                ConditionLabel = ConditionLabelFor(result.HealthStatus),
                TriggerCode = "photo_diagnosis"
            };
            await _plantPhotoRepository.AddAsync(diagnosisPhoto, cancellationToken);
            await _aiRunRepository.AddAsync(aiRun, cancellationToken);
            await _healthAssessmentRepository.AddAsync(healthAssessment, cancellationToken);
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

        return assessedResult;
    }

    private async Task<PlantComparisonDiagnosisDto> AnalyzePhotoComparisonAsync(
        Plant plant,
        PlantPhoto referencePhoto,
        Stream originalImage,
        Stream currentImage,
        string currentContentType,
        CancellationToken cancellationToken)
    {
        var scientificName = plant.SpeciesId is { } speciesId
            ? await _speciesRepository.GetByIdAsync(speciesId, cancellationToken)
            : null;
        originalImage.Position = 0;
        currentImage.Position = 0;
        return await _plantImageAnalyzer.ComparePlantPhotosAsync(
            originalImage,
            GetImageContentType(referencePhoto.StorageKey),
            currentImage,
            currentContentType,
            plant.Name,
            scientificName?.ScientificName ?? string.Empty,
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

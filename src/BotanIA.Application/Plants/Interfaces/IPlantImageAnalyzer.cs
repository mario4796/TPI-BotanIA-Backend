using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantImageAnalyzer
{
    Task<PlantIdentificationResult> AnalyzeAsync(
        Stream image,
        string contentType,
        string? suggestedName,
        CancellationToken cancellationToken);

    Task<PlantIdentificationResult> AnalyzeDetailedAsync(
        Stream image,
        string contentType,
        string? suggestedName,
        CancellationToken cancellationToken);

    Task<PlantIdentificationResult> CompleteCareSheetAsync(
        PlantIdentificationResult existingResult,
        CancellationToken cancellationToken);

    Task<PlantComparisonDiagnosisDto> ComparePlantPhotosAsync(
        Stream originalImage,
        string originalContentType,
        Stream currentImage,
        string currentContentType,
        string commonName,
        string scientificName,
        CancellationToken cancellationToken);

    Task<PlantComparisonDiagnosisDto> ComparePlantPhotosAsync(
        Stream originalImage,
        string originalContentType,
        Stream currentImage,
        string currentContentType,
        string commonName,
        string scientificName,
        PlantEvaluationContextDto? context,
        CancellationToken cancellationToken) =>
        ComparePlantPhotosAsync(
            originalImage,
            originalContentType,
            currentImage,
            currentContentType,
            commonName,
            scientificName,
            cancellationToken);
}

using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantIdentificationWorkflowService
{
    Task<PlantIdentificationResult> AnalyzeImageAsync(
        Stream imageStream,
        string contentType,
        string? suggestedName,
        bool detailed,
        CancellationToken cancellationToken = default);

    Task<PlantIdentificationResult> CompleteManualSheetAsync(
        string commonName,
        string? scientificName,
        CancellationToken cancellationToken = default);
}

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
}

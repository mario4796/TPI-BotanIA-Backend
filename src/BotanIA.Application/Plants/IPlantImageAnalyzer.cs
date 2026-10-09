namespace BotanIA.Application.Plants;

public interface IPlantImageAnalyzer
{
    Task<PlantIdentificationResult> AnalyzeAsync(
        Stream image,
        string contentType,
        CancellationToken cancellationToken);
}

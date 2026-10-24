using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants;

public interface IPlantSpeciesIdentifier
{
    Task<PlantIdentificationResult> IdentifyAsync(
        Stream image,
        string contentType,
        CancellationToken cancellationToken);
}

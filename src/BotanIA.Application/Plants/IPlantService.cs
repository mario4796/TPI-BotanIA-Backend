namespace BotanIA.Application.Plants;

public interface IPlantService
{
    Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(Guid userId, CancellationToken cancellationToken = default);
}


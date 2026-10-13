namespace BotanIA.Application.Plants;

public interface IPlantService
{
    Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto?> GetPlantDetailAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto> CreatePlantAsync(CreatePlantCommand command, CancellationToken cancellationToken = default);
}

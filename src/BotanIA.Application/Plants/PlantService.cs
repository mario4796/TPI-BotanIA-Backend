namespace BotanIA.Application.Plants;

public sealed class PlantService : IPlantService
{
    private readonly IPlantRepository _plantRepository;

    public PlantService(IPlantRepository plantRepository)
    {
        _plantRepository = plantRepository;
    }

    public Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetSummariesByUserIdAsync(userId, cancellationToken);
    }

    public Task<PlantDetailDto?> GetPlantDetailAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetDetailByIdAsync(plantId, userId, cancellationToken);
    }
}


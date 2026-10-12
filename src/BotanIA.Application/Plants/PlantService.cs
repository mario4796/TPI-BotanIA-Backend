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

    public Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetCatalogByUserIdAsync(userId, cancellationToken);
    }

    public async Task<object?> GetSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var stage = await _plantRepository.GetLifecycleStageAsync(plantId, userId, cancellationToken);
        if (stage is null)
        {
            return null;
        }

        if (string.Equals(stage, "seed", StringComparison.OrdinalIgnoreCase))
        {
            return await _plantRepository.GetSeedSheetByIdAsync(plantId, userId, cancellationToken);
        }

        return await _plantRepository.GetPlantSheetByIdAsync(plantId, userId, cancellationToken);
    }

    public Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetPlantSheetByIdAsync(plantId, userId, cancellationToken);
    }

    public Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(
        Guid plantId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return _plantRepository.GetSeedSheetByIdAsync(plantId, userId, cancellationToken);
    }
}


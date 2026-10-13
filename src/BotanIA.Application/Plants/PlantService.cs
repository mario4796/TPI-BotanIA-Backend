using BotanIA.Application.Interfaces;

namespace BotanIA.Application.Plants;

public sealed class PlantService : IPlantService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IUnitOfWork _unitOfWork;

    public PlantService(IPlantRepository plantRepository, IUnitOfWork unitOfWork)
    {
        _plantRepository = plantRepository;
        _unitOfWork = unitOfWork;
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

    public async Task<PlantCatalogItemDto?> ConvertSeedToPlantAsync(
        Guid seedId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(seedId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        if (string.Equals(plant.LifecycleStage, "seed", StringComparison.OrdinalIgnoreCase))
        {
            plant.LifecycleStage = "seedling";
            plant.UpdatedAt = DateTimeOffset.UtcNow;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return await _plantRepository.GetCatalogItemByIdAsync(seedId, userId, cancellationToken);
    }
}


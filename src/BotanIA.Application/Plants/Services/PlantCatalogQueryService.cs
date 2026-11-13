using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantCatalogQueryService : IPlantCatalogQueryService
{
    private readonly IPlantReadRepository _plantRepository;

    public PlantCatalogQueryService(IPlantReadRepository plantRepository)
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
        CancellationToken cancellationToken = default,
        Guid? locationId = null)
    {
        return _plantRepository.GetCatalogByUserIdAsync(userId, cancellationToken, locationId);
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

        if (string.Equals(stage, "seedling", StringComparison.OrdinalIgnoreCase))
        {
            return await _plantRepository.GetSeedlingSheetByIdAsync(plantId, userId, cancellationToken);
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

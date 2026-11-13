using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantCatalogQueryService
{
    Task<IReadOnlyList<PlantSummaryDto>> GetMyPlantsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto?> GetPlantDetailAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogAsync(Guid userId, CancellationToken cancellationToken = default, Guid? locationId = null);
    Task<object?> GetSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
}

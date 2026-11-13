using BotanIA.Application.Climate;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantReadRepository
{
    Task<IReadOnlyList<PlantSummaryDto>> GetSummariesByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto?> GetDetailByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantClimateCandidateDto>> GetClimateCandidatesByLocationIdAsync(
        Guid locationId,
        Guid userId,
        CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantCatalogItemDto>> GetCatalogByUserIdAsync(Guid userId, CancellationToken cancellationToken = default, Guid? locationId = null);
    Task<PlantCatalogItemDto?> GetCatalogItemByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<PlantSheetDataDto?> GetPlantSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedlingSheetDataDto?> GetSeedlingSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<SeedSheetDataDto?> GetSeedSheetByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<string?> GetLifecycleStageAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<IEnumerable<Plant>> GetPlantsByLocationAreaId(Guid locationAreaId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksByUserIdAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default);
}

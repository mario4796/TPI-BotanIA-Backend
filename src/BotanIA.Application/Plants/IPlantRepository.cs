using BotanIA.Domain.Entities;
using BotanIA.Application.Climate;

namespace BotanIA.Application.Plants;

public interface IPlantRepository
{
    Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantSummaryDto>> GetSummariesByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<PlantDetailDto?> GetDetailByIdAsync(Guid plantId, Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantClimateCandidateDto>> GetClimateCandidatesByLocationIdAsync(
        Guid locationId,
        CancellationToken cancellationToken = default);
    Task AddAsync(Plant plant, CancellationToken cancellationToken = default);
}

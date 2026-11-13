using BotanIA.Application.Climate;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantRepository : IPlantReadRepository
{
    Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddCareEventAsync(CareEvent careEvent, CancellationToken cancellationToken = default);
    Task AddAsync(Plant plant, CancellationToken cancellationToken = default);
}

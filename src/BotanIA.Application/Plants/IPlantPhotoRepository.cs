using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants;

public interface IPlantPhotoRepository
{
    Task<PlantPhoto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(PlantPhoto photo, CancellationToken cancellationToken = default);
}
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants;

public interface ISpeciesRepository
{
    Task<Species?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(Species species, CancellationToken cancellationToken = default);
}
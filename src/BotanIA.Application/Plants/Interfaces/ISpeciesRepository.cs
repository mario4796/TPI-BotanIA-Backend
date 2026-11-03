using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface ISpeciesRepository
{
    Task<Species?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Species?> GetByScientificNameAsync(string scientificName, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Species>> GetCatalogAsync(CancellationToken cancellationToken = default);
    Task AddAsync(Species species, CancellationToken cancellationToken = default);
}
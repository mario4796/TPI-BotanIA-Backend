using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class SpeciesRepository : ISpeciesRepository
{
    private readonly BotanIADbContext _db;

    public SpeciesRepository(BotanIADbContext db) => _db = db;

    public Task<Species?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Species.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Species?> GetByScientificNameAsync(
        string scientificName,
        CancellationToken cancellationToken = default)
        => _db.Species.FirstOrDefaultAsync(
            x => x.ScientificName != null && x.ScientificName.ToLower() == scientificName.ToLower(),
            cancellationToken);

    public async Task<IReadOnlyList<Species>> GetCatalogAsync(
        CancellationToken cancellationToken = default)
        => await _db.Species
            .AsNoTracking()
            .Where(x => x.ScientificName != null)
            .OrderBy(x => x.CommonName)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(Species species, CancellationToken cancellationToken = default)
        => await _db.Species.AddAsync(species, cancellationToken);
}

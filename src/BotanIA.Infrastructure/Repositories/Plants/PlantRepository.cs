using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantRepository : IPlantRepository
{
    private readonly BotanIADbContext _db;

    public PlantRepository(BotanIADbContext db) => _db = db;

    public Task<Plant?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.Plants.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(Plant plant, CancellationToken cancellationToken = default)
        => await _db.Plants.AddAsync(plant, cancellationToken);

    public async Task AddCareEventAsync(CareEvent careEvent, CancellationToken cancellationToken = default)
        => await _db.CareEvents.AddAsync(careEvent, cancellationToken);
}

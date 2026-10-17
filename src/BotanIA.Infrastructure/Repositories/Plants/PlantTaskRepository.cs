using BotanIA.Application.Plants;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Plants;

public sealed class PlantTaskRepository : IPlantTaskRepository
{
    private readonly BotanIADbContext _db;

    public PlantTaskRepository(BotanIADbContext db) => _db = db;

    public Task<PlantTask?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.PlantTasks.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(PlantTask task, CancellationToken cancellationToken = default)
        => await _db.PlantTasks.AddAsync(task, cancellationToken);
}

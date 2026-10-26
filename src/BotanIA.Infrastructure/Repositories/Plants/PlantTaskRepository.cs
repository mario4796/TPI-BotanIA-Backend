using BotanIA.Application.Plants.Interfaces;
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

    public async Task<IReadOnlyList<PlantTask>> GetPendingByPlantIdAsync(Guid plantId, CancellationToken cancellationToken = default)
        => await _db.PlantTasks
            .Where(x => x.PlantId == plantId && x.Status == "pending")
            .ToListAsync(cancellationToken);

    public async Task AddAsync(PlantTask task, CancellationToken cancellationToken = default)
        => await _db.PlantTasks.AddAsync(task, cancellationToken);

    public Task<PlantTask?> GetNextPendingAsync(
        Guid plantId,
        string actionType,
        CancellationToken cancellationToken = default)
        => _db.PlantTasks
            .Where(task => task.PlantId == plantId
                           && task.ActionType == actionType
                           && task.Status == "pending")
            .OrderBy(task => task.DueAt)
            .FirstOrDefaultAsync(cancellationToken);
}

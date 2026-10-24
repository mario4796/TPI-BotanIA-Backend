using BotanIA.Application.Devices.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Devices;

public sealed class DevicePlantAssignmentRepository : IDevicePlantAssignmentRepository
{
    private readonly BotanIADbContext _db;

    public DevicePlantAssignmentRepository(BotanIADbContext db) => _db = db;

    public Task<DevicePlantAssignment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.DevicePlantAssignments.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<DevicePlantAssignment>> GetActiveByPlantIdAsync(Guid plantId, CancellationToken cancellationToken = default)
        => await _db.DevicePlantAssignments
            .Where(x => x.PlantId == plantId && x.UnassignedAt == null)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(DevicePlantAssignment assignment, CancellationToken cancellationToken = default)
        => await _db.DevicePlantAssignments.AddAsync(assignment, cancellationToken);
}

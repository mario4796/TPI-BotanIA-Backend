using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Devices;

public sealed class DeviceSensorRepository : IDeviceSensorRepository
{
    private readonly BotanIADbContext _db;

    public DeviceSensorRepository(BotanIADbContext db) => _db = db;

    public Task<DeviceSensor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.DeviceSensors.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(DeviceSensor sensor, CancellationToken cancellationToken = default)
        => await _db.DeviceSensors.AddAsync(sensor, cancellationToken);
}

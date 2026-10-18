using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Devices;

public sealed class DeviceCommandRepository : IDeviceCommandRepository
{
    private readonly BotanIADbContext _db;

    public DeviceCommandRepository(BotanIADbContext db) => _db = db;

    public Task<DeviceCommand?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _db.DeviceCommands.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(DeviceCommand command, CancellationToken cancellationToken = default)
        => await _db.DeviceCommands.AddAsync(command, cancellationToken);
}

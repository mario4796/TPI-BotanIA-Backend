using BotanIA.Application.Devices;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BotanIA.Infrastructure.Repositories.Devices;

public sealed class DeviceCommandEventRepository : IDeviceCommandEventRepository
{
    private readonly BotanIADbContext _db;

    public DeviceCommandEventRepository(BotanIADbContext db) => _db = db;

    public Task<DeviceCommandEvent?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
        => _db.DeviceCommandEvents.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(DeviceCommandEvent commandEvent, CancellationToken cancellationToken = default)
        => await _db.DeviceCommandEvents.AddAsync(commandEvent, cancellationToken);
}

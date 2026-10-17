using BotanIA.Domain.Entities;

namespace BotanIA.Application.Devices.Interfaces;

public interface IDeviceCommandEventRepository //Cada cambio de estado del comando (publicado, recibido, falló) se agrega por este puerto. El Id es long porque esa tabla no usa Guid.
{
    Task<DeviceCommandEvent?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task AddAsync(DeviceCommandEvent commandEvent, CancellationToken cancellationToken = default);
}
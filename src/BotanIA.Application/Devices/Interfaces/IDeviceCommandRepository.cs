using BotanIA.Domain.Entities;

namespace BotanIA.Application.Devices.Interfaces;

public interface IDeviceCommandRepository //El pedido de riego entra por acá. El servicio arma el DeviceCommand y lo entrega a este puerto; no escribe el INSERT.
{
    Task<DeviceCommand?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(DeviceCommand command, CancellationToken cancellationToken = default);
}
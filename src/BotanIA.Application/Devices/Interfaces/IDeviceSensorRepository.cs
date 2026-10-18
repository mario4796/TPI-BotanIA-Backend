using BotanIA.Domain.Entities;

namespace BotanIA.Application.Devices.Interfaces;

public interface IDeviceSensorRepository  //caso de uso de una placa necesita dar de alta el sensor y recuperarlo
{
    Task<DeviceSensor?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task AddAsync(DeviceSensor sensor, CancellationToken cancellationToken = default);
}
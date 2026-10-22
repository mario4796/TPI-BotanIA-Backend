using BotanIA.Domain.Entities;

namespace BotanIA.Application.Devices.Interfaces;

public interface IDevicePlantAssignmentRepository //Sirve para registrar qué planta tiene la placa ahora y leer esa asignación
{
    Task<DevicePlantAssignment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DevicePlantAssignment>> GetActiveByPlantIdAsync(Guid plantId, CancellationToken cancellationToken = default);
    Task AddAsync(DevicePlantAssignment assignment, CancellationToken cancellationToken = default);
}

using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantTaskRepository //La tarea pendiente ("regar el viernes") y el momento en que se cumple viven en la feature de plantas. El archivo no se llama ITaskRepository para no chocar con el Task
{
    Task<PlantTask?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PlantTask>> GetPendingByPlantIdAsync(Guid plantId, CancellationToken cancellationToken = default);
    Task AddAsync(PlantTask task, CancellationToken cancellationToken = default);
    Task<PlantTask?> GetNextPendingAsync(
        Guid plantId,
        string actionType,
        CancellationToken cancellationToken = default);
}

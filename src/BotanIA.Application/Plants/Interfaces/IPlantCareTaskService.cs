using BotanIA.Application.Plants.DTOs;

namespace BotanIA.Application.Plants.Interfaces;

public interface IPlantCareTaskService
{
    Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default);

    Task<PlantTaskDto?> CompleteDiagnosisTaskAsync(
        Guid plantId,
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<WateringResultDto?> RecordWateringAsync(
        Guid plantId,
        Guid userId,
        Guid? taskId,
        bool watered,
        decimal? amount,
        string? unit,
        string? notes,
        CancellationToken cancellationToken = default);
}

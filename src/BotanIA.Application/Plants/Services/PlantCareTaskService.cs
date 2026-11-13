using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Domain.Entities;

namespace BotanIA.Application.Plants.Services;

public sealed class PlantCareTaskService : IPlantCareTaskService
{
    private readonly IPlantRepository _plantRepository;
    private readonly IPlantReadRepository _plantReadRepository;
    private readonly IPlantTaskRepository _plantTaskRepository;
    private readonly ICareEventRepository _careEventRepository;
    private readonly INotificationRepository _notificationRepository;
    private readonly IUnitOfWork _unitOfWork;

    public PlantCareTaskService(
        IPlantRepository plantRepository,
        IPlantReadRepository plantReadRepository,
        IPlantTaskRepository plantTaskRepository,
        ICareEventRepository careEventRepository,
        INotificationRepository notificationRepository,
        IUnitOfWork unitOfWork)
    {
        _plantRepository = plantRepository;
        _plantReadRepository = plantReadRepository;
        _plantTaskRepository = plantTaskRepository;
        _careEventRepository = careEventRepository;
        _notificationRepository = notificationRepository;
        _unitOfWork = unitOfWork;
    }

    public Task<IReadOnlyList<PlantTaskListItemDto>> GetTasksAsync(
        Guid userId,
        DateTimeOffset? from,
        DateTimeOffset? to,
        CancellationToken cancellationToken = default)
    {
        if (from.HasValue && to.HasValue && from > to)
        {
            throw new InvalidOperationException("El inicio del período no puede ser posterior al final.");
        }
        if (from.HasValue && to.HasValue && to.Value - from.Value > TimeSpan.FromDays(31))
        {
            throw new InvalidOperationException("El período consultado no puede superar los 31 días.");
        }
        return _plantReadRepository.GetTasksByUserIdAsync(userId, from, to, cancellationToken);
    }

    public async Task<PlantTaskDto?> CompleteDiagnosisTaskAsync(
        Guid plantId,
        Guid taskId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var task = await _plantTaskRepository.GetByIdAsync(taskId, cancellationToken);
        if (task is null || task.PlantId != plantId)
        {
            return null;
        }

        if (task.ActionType != "diagnosis" || task.Status != "pending")
        {
            throw new InvalidOperationException("Solo se pueden completar tareas de diagnóstico pendientes.");
        }

        if (plant.LifecycleStage is "seed" or "seedling")
        {
            throw new InvalidOperationException("Las tareas de diagnóstico solo están disponibles para plantas.");
        }

        var now = DateTimeOffset.UtcNow;
        task.Status = "completed";
        task.CompletedAt = now;
        task.UpdatedAt = now;

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notificationRepository.ResolveTaskNotificationAsync(task.Id, now, cancellationToken);

        return ToPlantTaskDto(task);
    }

    public async Task<WateringResultDto?> RecordWateringAsync(
        Guid plantId,
        Guid userId,
        Guid? taskId,
        bool watered,
        decimal? amount,
        string? unit,
        string? notes,
        CancellationToken cancellationToken = default)
    {
        var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
        if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != userId)
        {
            return null;
        }

        var task = taskId.HasValue
            ? await _plantTaskRepository.GetByIdAsync(taskId.Value, cancellationToken)
            : await _plantTaskRepository.GetNextPendingAsync(plantId, "water", cancellationToken);

        if (taskId.HasValue && task is null)
        {
            throw new InvalidOperationException("La tarea de riego no existe.");
        }

        if (task is not null
            && (task.PlantId != plantId || task.ActionType != "water" || task.Status != "pending"))
        {
            throw new InvalidOperationException("La tarea de riego no existe o ya fue resuelta.");
        }

        if (!watered && task is null)
        {
            throw new InvalidOperationException("No hay una tarea de riego pendiente para omitir.");
        }

        var now = DateTimeOffset.UtcNow;
        if (watered)
        {
            if (amount.HasValue != !string.IsNullOrWhiteSpace(unit))
            {
                throw new InvalidOperationException("La cantidad y la unidad deben informarse juntas.");
            }

            var careEvent = new CareEvent
            {
                PlantId = plantId,
                PerformedByUserId = userId,
                CareType = "watering",
                Amount = amount,
                Unit = amount.HasValue ? unit!.Trim() : null,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
                Source = "manual",
                OccurredAt = now
            };

            await _careEventRepository.AddAsync(careEvent, cancellationToken);

            if (task is not null)
            {
                task.Status = "completed";
                task.CompletedAt = now;
                task.CompletedByCareEventId = careEvent.Id;
                task.UpdatedAt = now;
            }
        }
        else
        {
            task!.Status = "skipped";
            task.CompletedAt = now;
            task.UpdatedAt = now;
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (task is not null)
        {
            await _notificationRepository.ResolveTaskNotificationAsync(task.Id, now, cancellationToken);
        }

        return new WateringResultDto(watered, task?.Id, task?.Status, now);
    }

    private static PlantTaskDto ToPlantTaskDto(PlantTask task) =>
        new(task.Id, task.PlantId, task.ActionType, task.Title, task.Instructions, task.Status, task.DueAt);
}

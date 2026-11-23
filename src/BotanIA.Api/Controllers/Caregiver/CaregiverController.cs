using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Application.Locations;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using BotanIA.Application.TravelMode.DTOs;
using BotanIA.Application.TravelMode.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/caregiver")]
public class CaregiverController : ControllerBase
{
    private readonly ITravelModeService _travelModeService;
    private readonly ILocationAreaService _locationAreaService;
    private readonly ILocationAreaRepository _locationAreaRepository;
    private readonly IPlantCatalogQueryService _plantCatalogQueryService;
    private readonly IPlantCareTaskService _plantCareTaskService;
    private readonly IPlantRepository _plantRepository;
    private readonly IPlantTaskRepository _plantTaskRepository;
    private readonly ISeedlingLifecycleService _seedlingLifecycleService;
    private readonly INotificationRepository _notificationRepository;
    private readonly INotificationService _notificationService;

    public CaregiverController(
        ITravelModeService travelModeService,
        ILocationAreaService locationAreaService,
        ILocationAreaRepository locationAreaRepository,
        IPlantCatalogQueryService plantCatalogQueryService,
        IPlantCareTaskService plantCareTaskService,
        IPlantRepository plantRepository,
        IPlantTaskRepository plantTaskRepository,
        ISeedlingLifecycleService seedlingLifecycleService,
        INotificationRepository notificationRepository,
        INotificationService notificationService)
    {
        _travelModeService = travelModeService;
        _locationAreaService = locationAreaService;
        _locationAreaRepository = locationAreaRepository;
        _plantCatalogQueryService = plantCatalogQueryService;
        _plantCareTaskService = plantCareTaskService;
        _plantRepository = plantRepository;
        _plantTaskRepository = plantTaskRepository;
        _seedlingLifecycleService = seedlingLifecycleService;
        _notificationRepository = notificationRepository;
        _notificationService = notificationService;
    }

    /// <summary>Obtiene los ambientes del jardín, sus plantas y como máximo 1 tarea diaria por tipo para el cuidador.</summary>
    [HttpGet("{token}/garden")]
    [ProducesResponseType<IReadOnlyList<CaregiverAreaDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetGarden(string token, CancellationToken cancellationToken)
    {
        try
        {
            var travelMode = await _travelModeService.ValidateTokenAsync(token, cancellationToken);

            var areas = await _locationAreaService.GetMineByLocationAsync(
                travelMode.LocationId,
                travelMode.UserId,
                cancellationToken);

            var plants = await _plantCatalogQueryService.GetCatalogAsync(
                travelMode.UserId,
                cancellationToken,
                travelMode.LocationId);

            var tasks = await _plantCareTaskService.GetTasksAsync(
                travelMode.UserId,
                null,
                null,
                cancellationToken);

            var allActiveNotifications = await _notificationRepository.ListByUserIdAsync(
                travelMode.UserId,
                cancellationToken);

            // Solo tareas activas en "Cuidados diarios" (descarta tareas futuras y ya completadas)
            var activeTaskIds = allActiveNotifications
                .Where(n => n.SourceType == "task" && n.ResolvedAt == null && n.SourceId != Guid.Empty)
                .Select(n => n.SourceId)
                .ToHashSet();

            // Máximo 1 alerta climática activa por planta
            var weatherAlertsByPlant = allActiveNotifications
                .Where(n => n.SourceType == "weather" && n.TargetId.HasValue && n.ResolvedAt == null)
                .GroupBy(n => n.TargetId!.Value)
                .ToDictionary(g => g.Key, g => g.Take(1).ToList());

            var tasksByPlant = tasks
                .Where(t => string.Equals(t.Status, "pending", StringComparison.OrdinalIgnoreCase)
                            && activeTaskIds.Contains(t.Id))
                .GroupBy(t => t.PlantId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Dejar como máximo 1 tarea de riego, 1 de clima y 1 de diagnóstico por planta
            var allTasksByPlant = plants.ToDictionary(
                p => p.Id,
                p =>
                {
                    var plantTasks = tasksByPlant.TryGetValue(p.Id, out var t)
                        ? t
                        : new List<PlantTaskListItemDto>();

                    var singleWaterTask = plantTasks
                        .Where(x => IsWaterAction(x.ActionType))
                        .Take(1);

                    var singleDiagnosisTask = plantTasks
                        .Where(x => !IsWaterAction(x.ActionType))
                        .Take(1);

                    var singleClimateAlert = weatherAlertsByPlant.TryGetValue(p.Id, out var alerts)
                        ? alerts.Take(1).Select(a => new PlantTaskListItemDto(
                            a.Id,
                            p.Id,
                            p.Name,
                            "climate",
                            a.Title,
                            a.Body,
                            "pending",
                            a.CreatedAt))
                        : Enumerable.Empty<PlantTaskListItemDto>();

                    return (IReadOnlyList<PlantTaskListItemDto>)singleWaterTask
                        .Concat(singleClimateAlert)
                        .Concat(singleDiagnosisTask)
                        .ToList();
                });

            var gardenAreas = areas.Select(area =>
            {
                var areaPlants = plants
                    .Where(p => p.LocationAreaId == area.Id)
                    .Select(p => new CaregiverPlantDto(
                        p.Id,
                        p.Name,
                        p.ScientificName,
                        p.Category,
                        p.Image,
                        p.NextWatering,
                        p.Moisture,
                        p.Status,
                        p.LifecycleStage,
                        allTasksByPlant.GetValueOrDefault(p.Id, Array.Empty<PlantTaskListItemDto>())
                    ))
                    .ToList();

                return new CaregiverAreaDto(
                    area.Id,
                    area.LocationId,
                    area.Name,
                    area.AreaType,
                    area.Exposure,
                    areaPlants
                );
            }).ToList();

            var unassignedPlants = plants
                .Where(p => !p.LocationAreaId.HasValue || !areas.Any(a => a.Id == p.LocationAreaId.Value))
                .Select(p => new CaregiverPlantDto(
                    p.Id,
                    p.Name,
                    p.ScientificName,
                    p.Category,
                    p.Image,
                    p.NextWatering,
                    p.Moisture,
                    p.Status,
                    p.LifecycleStage,
                    allTasksByPlant.GetValueOrDefault(p.Id, Array.Empty<PlantTaskListItemDto>())
                ))
                .ToList();

            if (unassignedPlants.Count > 0)
            {
                gardenAreas.Add(new CaregiverAreaDto(
                    Guid.Empty,
                    travelMode.LocationId,
                    gardenAreas.Count == 0 ? "General" : "Otras",
                    null,
                    null,
                    unassignedPlants
                ));
            }

            return Ok(gardenAreas);
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Modo viaje no encontrado",
                Detail = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Modo viaje no válido",
                Detail = ex.Message
            });
        }
    }

    /// <summary>Completa la tarea y cierra todas las pendientes del mismo tipo en esa planta.</summary>
    [HttpPost("{token}/plants/{plantId:guid}/care/{taskType}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> CompleteCareTask(
        string token,
        Guid plantId,
        string taskType,
        [FromQuery] Guid? taskId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CaregiverCareRequest? request,
        CancellationToken cancellationToken)
    {
        try
        {
            var travelMode = await _travelModeService.ValidateTokenAsync(token, cancellationToken);

            var plant = await _plantRepository.GetByIdAsync(plantId, cancellationToken);
            if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != travelMode.UserId || plant.LocationId != travelMode.LocationId)
            {
                throw new KeyNotFoundException("La planta no fue encontrada.");
            }

            if (plant.LocationAreaId.HasValue)
            {
                var areas = await _locationAreaRepository.GetAllByLocationIdAndUserIdAsync(
                    travelMode.LocationId,
                    travelMode.UserId,
                    cancellationToken);

                if (!areas.Any(a => a.Id == plant.LocationAreaId.Value))
                {
                    throw new KeyNotFoundException("La planta no fue encontrada.");
                }
            }

            var effectiveTaskId = request?.TaskId ?? taskId;
            var normalizedTaskType = taskType?.Trim().ToLowerInvariant();

            if (normalizedTaskType is "water" or "watering" or "riego")
            {
                var isSeed = string.Equals(plant.LifecycleStage, "seed", StringComparison.OrdinalIgnoreCase);
                if (isSeed)
                {
                    var confirmed = await _seedlingLifecycleService.ConfirmSeedWateringAsync(
                        plantId,
                        travelMode.UserId,
                        cancellationToken);
                    if (!confirmed)
                    {
                        throw new KeyNotFoundException("La semilla no fue encontrada.");
                    }
                }
                else
                {
                    var result = await _plantCareTaskService.RecordWateringAsync(
                        plantId,
                        travelMode.UserId,
                        effectiveTaskId,
                        watered: true,
                        amount: null,
                        unit: null,
                        notes: string.IsNullOrWhiteSpace(request?.Notes) ? "Completado por cuidador" : request.Notes.Trim(),
                        cancellationToken);

                    if (result is null)
                    {
                        throw new KeyNotFoundException("La planta no fue encontrada.");
                    }
                }

                // Cerrar cualquier otra tarea y notificación pendiente de riego de esa misma planta
                await ResolveRemainingTasksByCategoryAsync(
                    travelMode.UserId,
                    plantId,
                    isWaterCategory: true,
                    cancellationToken);
            }
            else if (normalizedTaskType is "diagnosis" or "diagnostico")
            {
                var targetTaskId = effectiveTaskId;
                if (!targetTaskId.HasValue)
                {
                    var pendingTask = await _plantTaskRepository.GetNextPendingAsync(plantId, "diagnosis", cancellationToken);
                    if (pendingTask is null)
                    {
                        throw new InvalidOperationException("No hay una tarea de diagnóstico pendiente para completar.");
                    }
                    targetTaskId = pendingTask.Id;
                }

                var task = await _plantCareTaskService.CompleteDiagnosisTaskAsync(
                    plantId,
                    targetTaskId.Value,
                    travelMode.UserId,
                    cancellationToken);

                if (task is null)
                {
                    throw new KeyNotFoundException("La planta o tarea no fue encontrada.");
                }

                // Cerrar cualquier otra tarea y notificación pendiente de diagnóstico de esa misma planta
                await ResolveRemainingTasksByCategoryAsync(
                    travelMode.UserId,
                    plantId,
                    isWaterCategory: false,
                    cancellationToken);
            }
            else if (normalizedTaskType is "climate" or "clima")
            {
                if (!effectiveTaskId.HasValue)
                {
                    throw new InvalidOperationException("Se requiere el identificador de la alerta climática.");
                }

                var resolved = await _notificationService.ResolveAsync(
                    effectiveTaskId.Value,
                    travelMode.UserId,
                    cancellationToken);

                if (!resolved)
                {
                    throw new KeyNotFoundException("La alerta climática no fue encontrada o ya fue resuelta.");
                }

                // Cerrar también todas las alertas climáticas activas de esa misma planta
                var activeNotifications = await _notificationRepository.ListByUserIdAsync(
                    travelMode.UserId,
                    cancellationToken);

                var remainingWeatherIds = activeNotifications
                    .Where(n => n.SourceType == "weather" && n.TargetId == plantId && n.ResolvedAt == null)
                    .Select(n => n.Id)
                    .ToList();

                foreach (var weatherId in remainingWeatherIds)
                {
                    await _notificationService.ResolveAsync(weatherId, travelMode.UserId, cancellationToken);
                }
            }
            else
            {
                throw new InvalidOperationException($"El tipo de tarea '{taskType}' no es soportado.");
            }

            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Recurso no encontrado",
                Detail = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Operación no válida",
                Detail = ex.Message
            });
        }
    }

    private async Task ResolveRemainingTasksByCategoryAsync(
        Guid userId,
        Guid plantId,
        bool isWaterCategory,
        CancellationToken cancellationToken)
    {
        var allTasks = await _plantCareTaskService.GetTasksAsync(userId, null, null, cancellationToken);
        var remainingTaskIds = allTasks
            .Where(t => t.PlantId == plantId
                        && string.Equals(t.Status, "pending", StringComparison.OrdinalIgnoreCase)
                        && (isWaterCategory ? IsWaterAction(t.ActionType) : !IsWaterAction(t.ActionType)))
            .Select(t => t.Id)
            .ToHashSet();

        if (remainingTaskIds.Count == 0)
        {
            return;
        }

        var activeNotifications = await _notificationRepository.ListByUserIdAsync(userId, cancellationToken);
        var notificationIdsToResolve = activeNotifications
            .Where(n => n.SourceType == "task"
                        && n.ResolvedAt == null
                        && remainingTaskIds.Contains(n.SourceId))
            .Select(n => n.Id)
            .ToList();

        foreach (var notificationId in notificationIdsToResolve)
        {
            await _notificationService.ResolveAsync(notificationId, userId, cancellationToken);
        }
    }

    private static bool IsWaterAction(string? actionType) =>
        string.Equals(actionType, "water", StringComparison.OrdinalIgnoreCase)
        || string.Equals(actionType, "watering", StringComparison.OrdinalIgnoreCase);
}
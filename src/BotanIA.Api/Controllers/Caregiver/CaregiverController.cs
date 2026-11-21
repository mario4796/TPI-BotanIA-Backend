using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Application.Locations;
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

    public CaregiverController(
        ITravelModeService travelModeService,
        ILocationAreaService locationAreaService,
        ILocationAreaRepository locationAreaRepository,
        IPlantCatalogQueryService plantCatalogQueryService,
        IPlantCareTaskService plantCareTaskService,
        IPlantRepository plantRepository,
        IPlantTaskRepository plantTaskRepository)
    {
        _travelModeService = travelModeService;
        _locationAreaService = locationAreaService;
        _locationAreaRepository = locationAreaRepository;
        _plantCatalogQueryService = plantCatalogQueryService;
        _plantCareTaskService = plantCareTaskService;
        _plantRepository = plantRepository;
        _plantTaskRepository = plantTaskRepository;
    }

    /// <summary>Obtiene los ambientes del jardín, sus plantas y las tareas diarias de cuidado para el cuidador temporal.</summary>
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

            var tasksByPlant = tasks
                .GroupBy(t => t.PlantId)
                .ToDictionary(g => g.Key, g => (IReadOnlyList<PlantTaskListItemDto>)g.ToList());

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
                        tasksByPlant.GetValueOrDefault(p.Id, Array.Empty<PlantTaskListItemDto>())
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
                    tasksByPlant.GetValueOrDefault(p.Id, Array.Empty<PlantTaskListItemDto>())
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

    /// <summary>Registra o completa una tarea de cuidado en una planta dentro del modo viaje.</summary>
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
            if (plant is null || plant.ArchivedAt is not null || plant.OwnerUserId != travelMode.UserId || plant.LocationId != travelMode.LocationId || !plant.LocationAreaId.HasValue)
            {
                throw new KeyNotFoundException("La planta no fue encontrada.");
            }

            var areas = await _locationAreaRepository.GetAllByLocationIdAndUserIdAsync(
                travelMode.LocationId,
                travelMode.UserId,
                cancellationToken);

            if (!areas.Any(a => a.Id == plant.LocationAreaId.Value))
            {
                throw new KeyNotFoundException("La planta no fue encontrada.");
            }

            var effectiveTaskId = request?.TaskId ?? taskId;
            var normalizedTaskType = taskType?.Trim().ToLowerInvariant();

            if (normalizedTaskType is "water" or "watering" or "riego")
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
}

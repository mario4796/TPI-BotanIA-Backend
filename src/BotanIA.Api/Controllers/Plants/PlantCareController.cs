using BotanIA.Api.Contracts.Plants;
using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plants")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PlantCareController(
    IPlantCareTaskService careTaskService,
    ISeedlingLifecycleService seedlingService) : ControllerBase
{
    [HttpPost("{id:guid}/tasks/{taskId:guid}/complete")]
    [ProducesResponseType<PlantTaskDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantTaskDto>> CompleteDiagnosisTask(
        Guid id,
        Guid taskId,
        CancellationToken cancellationToken)
    {
        try
        {
            var task = await careTaskService.CompleteDiagnosisTaskAsync(
                id,
                taskId,
                User.GetUserId(),
                cancellationToken);
            return task is null ? NotFound() : Ok(task);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo completar la tarea.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("{id:guid}/watering")]
    [ProducesResponseType<WateringResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<WateringResultDto>> RecordWatering(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] WateringRequest? request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            var confirmed = await seedlingService.ConfirmSeedWateringAsync(id, User.GetUserId(), cancellationToken);
            return confirmed ? Ok(true) : NotFound(new { message = "Semilla no encontrada o sin autorización." });
        }

        if (request.Amount < 0
            || request.Amount.HasValue != !string.IsNullOrWhiteSpace(request.Unit)
            || (!request.Watered && (request.Amount.HasValue || !string.IsNullOrWhiteSpace(request.Unit))))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La cantidad de riego no es válida.",
                Detail = "La cantidad debe ser no negativa y debe informarse junto con su unidad."
            });
        }

        try
        {
            var result = await careTaskService.RecordWateringAsync(
                id,
                User.GetUserId(),
                request.TaskId,
                request.Watered,
                request.Amount,
                request.Unit,
                request.Notes,
                cancellationToken);
            return result is null ? NotFound() : Ok(result);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo registrar la revisión de humedad.",
                Detail = exception.Message
            });
        }
    }
}

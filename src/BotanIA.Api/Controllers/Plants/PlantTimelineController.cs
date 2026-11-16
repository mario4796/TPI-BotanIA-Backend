using BotanIA.Application.Plants.DTOs;
using BotanIA.Application.Plants.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plants/{plantId:guid}/timeline")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PlantTimelineController(IPlantTimelineService timeline) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PlantTimelineDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantTimelineDto>> Get(Guid plantId, CancellationToken cancellationToken)
    {
        var result = await timeline.GetAsync(plantId, User.GetUserId(), cancellationToken);
        return result is null ? NotFound(Missing()) : Ok(result);
    }

    [HttpPost("{assessmentId:guid}/observations")]
    [ProducesResponseType<PlantTimelineObservationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlantTimelineObservationDto>> AddObservation(
        Guid plantId,
        Guid assessmentId,
        CreatePlantTimelineObservationRequest request,
        CancellationToken cancellationToken)
    {
        var text = request.Text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > 500)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La observación no es válida.",
                Detail = "Escribí una nota de hasta 500 caracteres."
            });
        }

        var created = await timeline.AddObservationAsync(plantId, assessmentId, User.GetUserId(), text, cancellationToken);
        return created is null
            ? NotFound(Missing())
            : StatusCode(StatusCodes.Status201Created, created);
    }

    private static ProblemDetails Missing() => new()
    {
        Title = "Planta no encontrada",
        Detail = "No se encontró la planta para este usuario."
    };
}
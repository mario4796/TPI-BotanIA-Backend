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

    [HttpGet("pdf")]
    [Produces("application/pdf")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ExportPdf(
        Guid plantId,
        [FromQuery] string? filter,
        CancellationToken cancellationToken)
    {
        var result = await timeline.ExportPdfAsync(plantId, User.GetUserId(), filter, cancellationToken);
        return result.Status switch
        {
            PlantTimelinePdfExportStatus.Success => File(
                result.Content!,
                "application/pdf",
                result.FileName ?? "botania-historial.pdf"),
            PlantTimelinePdfExportStatus.InvalidFilter => BadRequest(new ProblemDetails
            {
                Title = "Filtro inválido",
                Detail = result.ErrorDetail
            }),
            PlantTimelinePdfExportStatus.UnsupportedLifecycle => Conflict(new ProblemDetails
            {
                Title = "Historial en PDF no disponible",
                Detail = result.ErrorDetail
            }),
            _ => NotFound(Missing())
        };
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
using BotanIA.Application.Guidance.DTOs;
using BotanIA.Application.Guidance.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/outbreaks")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class OutbreaksController(IOutbreakQueryService outbreakQueryService) : ControllerBase
{
    /// <summary>Obtiene los focos preventivos anónimos activos para la localidad del domicilio indicado que afectan a plantas del usuario.</summary>
    [HttpGet("active")]
    [ProducesResponseType<IReadOnlyList<ActiveOutbreakDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ActiveOutbreakDto>>> GetActive(
        [FromQuery] Guid? locationId,
        CancellationToken cancellationToken)
    {
        var result = await outbreakQueryService.GetActiveForLocationAsync(
            locationId,
            User.GetRequiredUserId(),
            cancellationToken);

        if (result.Status == ActiveOutbreaksQueryStatus.LocationNotFound)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Domicilio no encontrado",
                Detail = "No se encontró el domicilio solicitado para el usuario autenticado."
            });
        }

        return Ok(result.Outbreaks);
    }
}

using BotanIA.Application.Plans.DTOs;
using BotanIA.Application.Plans.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/plans")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class PlansController(IPlanEntitlementService entitlements) : ControllerBase
{
    /// <summary>Obtiene el plan actual, límites y consumo mensual de cuotas del usuario autenticado.</summary>
    [HttpGet("me")]
    [ProducesResponseType<PlanEntitlementsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PlanEntitlementsDto>> GetMine(
        [FromQuery] Guid? plantId,
        CancellationToken cancellationToken)
    {
        var summary = await entitlements.GetEntitlementsSummaryAsync(
            User.GetRequiredUserId(),
            plantId,
            cancellationToken);

        if (summary is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Usuario no encontrado",
                Detail = "No se encontró un perfil activo para la sesión actual."
            });
        }

        return Ok(summary);
    }
}

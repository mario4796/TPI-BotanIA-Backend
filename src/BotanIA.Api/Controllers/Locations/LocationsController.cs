using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.Locations;
using BotanIA.Application.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/locations")]
public sealed class LocationsController(ILocationService locations) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LocationDto>>> GetMine(CancellationToken cancellationToken) =>
        Ok(await locations.GetMineAsync(GetCurrentUserId(), cancellationToken));

    [HttpPost]
    [ProducesResponseType<LocationDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LocationDto>> Create(
        CreateLocationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await locations.CreateAsync(GetCurrentUserId(), request, cancellationToken);
            return CreatedAtAction(nameof(GetMine), created);
        }
        catch (PlanLimitExceededException exception)
        {
            return StatusCode(StatusCodes.Status403Forbidden, PlanProblemDetails.ForLimitExceeded(exception));
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails { Title = "No se pudo guardar el domicilio", Detail = exception.Message });
        }
    }

    [HttpPut("{locationId:guid}")]
    [ProducesResponseType<LocationDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LocationDto>> Update(
        Guid locationId,
        UpdateLocationRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await locations.UpdateAsync(locationId, GetCurrentUserId(), request, cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails { Title = "No se pudo actualizar el domicilio", Detail = exception.Message });
        }
    }

    [HttpPut("{locationId:guid}/default")]
    public async Task<IActionResult> SetDefault(Guid locationId, CancellationToken cancellationToken) =>
        await locations.SetDefaultAsync(locationId, GetCurrentUserId(), cancellationToken)
            ? NoContent()
            : NotFound();

    private Guid GetCurrentUserId()
    {
        var value = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                    ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(value, out var userId)
            ? userId
            : throw new UnauthorizedAccessException("La sesión no contiene un usuario válido.");
    }
}

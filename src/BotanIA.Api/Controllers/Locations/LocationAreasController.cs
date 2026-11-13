using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.Locations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/locations/{locationId:guid}/areas")]
public sealed class LocationAreasController(ILocationAreaService areas) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LocationAreaDto>>> GetMine(
        Guid locationId,
        CancellationToken cancellationToken) =>
        Ok(await areas.GetMineByLocationAsync(locationId, GetCurrentUserId(), cancellationToken));

    [HttpPost]
    public async Task<ActionResult<LocationAreaDto>> Create(
        Guid locationId,
        CreateLocationAreaRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var created = await areas.CreateAsync(
                locationId,
                GetCurrentUserId(),
                request,
                cancellationToken);
            return CreatedAtAction(nameof(GetMine), new { locationId }, created);
        }
        catch (InvalidOperationException exception)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo guardar el ambiente",
                Detail = exception.Message,
            });
        }
    }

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

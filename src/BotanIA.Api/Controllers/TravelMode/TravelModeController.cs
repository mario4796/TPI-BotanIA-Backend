using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using BotanIA.Application.TravelMode.DTOs;
using BotanIA.Application.TravelMode.Exceptions;
using BotanIA.Application.TravelMode.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/travel-mode")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public class TravelModeController : ControllerBase
{
    private readonly ITravelModeService _travelModeService;

    public TravelModeController(ITravelModeService travelModeService)
    {
        _travelModeService = travelModeService;
    }

    /// <summary>Inicia el modo viaje para una ubicación del usuario y genera el token/enlace para compartir.</summary>
    [HttpPost]
    [ProducesResponseType<TravelModeDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Start([FromBody] StartTravelModeRequest request, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized("No se pudo identificar al usuario.");
        }

        try
        {
            var result = await _travelModeService.StartAsync(userId.Value, request.LocationId, request.Days, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (ActiveTravelModeAlreadyExistsException ex)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Modo viaje ya activo",
                Detail = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo iniciar el modo viaje",
                Detail = ex.Message
            });
        }
    }

    /// <summary>Consulta el modo viaje activo para la ubicación especificada.</summary>
    [HttpGet("active")]
    [ProducesResponseType<TravelModeDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetActive([FromQuery] Guid locationId, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized("No se pudo identificar al usuario.");
        }

        try
        {
            var result = await _travelModeService.GetActiveAsync(userId.Value, locationId, cancellationToken);
            if (result is null)
            {
                return NotFound(new ProblemDetails
                {
                    Title = "Modo viaje no encontrado",
                    Detail = "No hay un modo viaje activo para el domicilio especificado."
                });
            }

            return Ok(result);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Error al consultar modo viaje",
                Detail = ex.Message
            });
        }
    }

    /// <summary>Cancela o revoca un modo viaje existente del usuario autenticado.</summary>
    [HttpPost("{id:guid}/cancel")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
        {
            return Unauthorized("No se pudo identificar al usuario.");
        }

        try
        {
            await _travelModeService.CancelAsync(userId.Value, id, cancellationToken);
            return NoContent();
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Modo viaje no encontrado",
                Detail = ex.Message
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo cancelar el modo viaje",
                Detail = ex.Message
            });
        }
    }

    private Guid? GetCurrentUserId()
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? User.FindFirst("sub")?.Value;

        return Guid.TryParse(userIdClaim, out var userId) ? userId : null;
    }
}

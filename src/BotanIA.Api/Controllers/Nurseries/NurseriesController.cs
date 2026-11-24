using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.ApiUsage;
using BotanIA.Application.Nurseries;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/nurseries")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class NurseriesController(INurseriesService nurseries) : ControllerBase
{
    /// <summary>Lista viveros reales de Google a 10 km o menos del domicilio de la persona autenticada.</summary>
    [HttpGet("nearby")]
    [ProducesResponseType<NearbyNurseriesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<NearbyNurseriesDto>> GetNearby(
        [FromQuery] Guid? locationId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await nurseries.GetNearbyAsync(GetCurrentUserId(), locationId, cancellationToken));
        }
        catch (NurseryOriginNotFoundException exception)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Domicilio inexistente", detail: exception.Message);
        }
        catch (NurseryLocationMissingException exception)
        {
            return Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: "Falta el domicilio", detail: exception.Message);
        }
        catch (ApiUsageLimitReachedException exception)
        {
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Límite diario de Google Places", detail: exception.Message);
        }
        catch (NurseryPlacesUnavailableException exception)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Viveros no disponibles", detail: exception.Message);
        }
    }

    /// <summary>Devuelve hasta cinco opiniones de Google de un vivero. La lista va vacía si Google no publicó texto.</summary>
    [HttpGet("{nurseryId:guid}/reviews")]
    [ProducesResponseType<NurseryReviewsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<NurseryReviewsDto>> GetReviews(
        Guid nurseryId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await nurseries.GetReviewsAsync(nurseryId, cancellationToken));
        }
        catch (NurseryNotFoundException exception)
        {
            return Problem(statusCode: StatusCodes.Status404NotFound, title: "Vivero inexistente", detail: exception.Message);
        }
        catch (ApiUsageLimitReachedException exception)
        {
            return Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Límite diario de Google Places", detail: exception.Message);
        }
        catch (NurseryPlacesUnavailableException exception)
        {
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Viveros no disponibles", detail: exception.Message);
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


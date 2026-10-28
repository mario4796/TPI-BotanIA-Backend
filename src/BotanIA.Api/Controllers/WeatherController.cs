using BotanIA.Application.Climate;
using BotanIA.Application.Locations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace BotanIA.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class WeatherController : ControllerBase
{
    private readonly IWeatherService _weatherService;
    private readonly IPlantClimateImpactService _plantClimateImpactService;
    private readonly ILocationRepository _locations;

    public WeatherController(
        IWeatherService weatherService,
        IPlantClimateImpactService plantClimateImpactService,
        ILocationRepository locations)
    {
        _weatherService = weatherService;
        _plantClimateImpactService = plantClimateImpactService;
        _locations = locations;
    }

    /// <summary>Obtiene el clima actual para una ubicación registrada.</summary>
    [HttpGet("locations/{locationId:guid}")]
    [ProducesResponseType<WeatherDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(StatusCodes.Status499ClientClosedRequest)]
    public async Task<ActionResult<WeatherDto>> GetByLocation(
        Guid locationId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (await _locations.GetByIdAndOwnerAsync(locationId, GetCurrentUserId(), cancellationToken) is null)
            {
                return NotFound();
            }
            return Ok(await _weatherService.GetByLocationIdAsync(locationId, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (WeatherLocationNotFoundException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Ubicación inexistente",
                detail: exception.Message);
        }
        catch (WeatherLocationCoordinatesMissingException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Ubicación sin coordenadas",
                detail: exception.Message);
        }
        catch (WeatherProviderException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Servicio meteorológico no disponible",
                detail: exception.Message);
        }
    }

    /// <summary>Obtiene el impacto del clima actual sobre las plantas de una ubicación.</summary>
    [HttpGet("locations/{locationId:guid}/plant-impacts")]
    [ProducesResponseType<IReadOnlyList<PlantClimateImpactDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(StatusCodes.Status499ClientClosedRequest)]
    public async Task<ActionResult<IReadOnlyList<PlantClimateImpactDto>>> GetPlantImpacts(
        Guid locationId,
        CancellationToken cancellationToken)
    {
        try
        {
            var userId = GetCurrentUserId();

            if (await _locations.GetByIdAndOwnerAsync(locationId, userId, cancellationToken) is null)
            {
                return NotFound();
            }

            // Le pasamos el userId directamente
            return Ok(await _plantClimateImpactService.GetByLocationIdAsync(locationId, userId, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status499ClientClosedRequest);
        }
        catch (WeatherLocationNotFoundException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Ubicación inexistente",
                detail: exception.Message);
        }
        catch (WeatherLocationCoordinatesMissingException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status422UnprocessableEntity,
                title: "Ubicación sin coordenadas",
                detail: exception.Message);
        }
        catch (WeatherProviderException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Servicio meteorológico no disponible",
                detail: exception.Message);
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


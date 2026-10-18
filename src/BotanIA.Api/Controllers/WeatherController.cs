using BotanIA.Application.Climate;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WeatherController : ControllerBase
{
    private readonly IWeatherService _weatherService;
    private readonly IPlantClimateImpactService _plantClimateImpactService;

    public WeatherController(
        IWeatherService weatherService,
        IPlantClimateImpactService plantClimateImpactService)
    {
        _weatherService = weatherService;
        _plantClimateImpactService = plantClimateImpactService;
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
            return Ok(await _plantClimateImpactService.GetByLocationIdAsync(locationId, cancellationToken));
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
}


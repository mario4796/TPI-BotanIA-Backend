using BotanIA.Application.Locations;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/geography")]
public sealed class GeographyController(IGeographyProvider geography) : ControllerBase
{
    [HttpGet("provinces")]
    public async Task<ActionResult<IReadOnlyList<ProvinceDto>>> GetProvinces(
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await geography.GetProvincesAsync(cancellationToken));
        }
        catch (HttpRequestException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Georef no está disponible",
                detail: exception.Message);
        }
    }

    [HttpGet("provinces/{provinceId}/localities")]
    public async Task<ActionResult<IReadOnlyList<LocalityDto>>> GetLocalities(
        string provinceId,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(await geography.GetLocalitiesAsync(provinceId, cancellationToken));
        }
        catch (HttpRequestException exception)
        {
            return Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Georef no está disponible",
                detail: exception.Message);
        }
    }
}

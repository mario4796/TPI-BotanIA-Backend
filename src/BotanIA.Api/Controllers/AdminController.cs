using BotanIA.Application.ApiUsage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
public class AdminController : ControllerBase
{
    private readonly IApiUsageTracker _apiUsageTracker;

    public AdminController(IApiUsageTracker apiUsageTracker)
    {
        _apiUsageTracker = apiUsageTracker;
    }

    /// <summary>Consulta el consumo diario de las APIs externas configuradas (OpenWeather y PlantNet).</summary>
    [HttpGet("api-usage")]
    [ProducesResponseType<List<ApiUsageSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetApiUsage(CancellationToken cancellationToken)
    {
        var resultado = await _apiUsageTracker.GetUsageSummaryAsync(cancellationToken);
        return Ok(resultado);
    }
}


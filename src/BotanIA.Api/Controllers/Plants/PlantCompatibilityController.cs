using BotanIA.Api.Middleware;
using BotanIA.Application.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class PlantCompatibilityController : ControllerBase
{
    private readonly IPlantCompatibilityService _compatibilityService;

    public PlantCompatibilityController(IPlantCompatibilityService compatibilityService)
    {
        _compatibilityService = compatibilityService;
    }

    [HttpGet("species/{scientificName}")]
    [RequirePremiumPlan(PlanFeatures.PlantCompatibility)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLocationAreaCompatibility(string scientificName, Guid locationId)
    {
        var userId = User.GetRequiredUserId();

        var result = await _compatibilityService.GetLocationAreaCompatibilityByScientificNameAsync(scientificName, userId, locationId);

        if (result == null)
        {
            return NotFound($"No se encontró una planta con el nombre científico '{scientificName}'.");
        }

        return Ok(result);
    }
}
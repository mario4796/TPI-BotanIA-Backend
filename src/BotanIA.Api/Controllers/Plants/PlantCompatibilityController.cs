using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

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
    public async Task<IActionResult> GetLocationAreaCompatibility(string scientificName, Guid locationId)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdClaim, out Guid userId))
        {
            return Unauthorized("No se pudo identificar al usuario.");
        }

        var result = await _compatibilityService.GetLocationAreaCompatibilityByScientificNameAsync(scientificName, userId, locationId);

        if (result == null)
        {
            return NotFound($"No se encontró una planta con el nombre científico '{scientificName}'.");
        }

        return Ok(result);
    }
}
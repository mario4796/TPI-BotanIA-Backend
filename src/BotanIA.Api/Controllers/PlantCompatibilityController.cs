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

    [HttpGet("species/{speciesId}")]
    public async Task<IActionResult> GetLocationAreaCompatibility(Guid speciesId)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(userIdClaim, out Guid userId))
        {
            return Unauthorized("No se pudo identificar al usuario.");
        }
        var result = await _compatibilityService.GetLocationAreaCompatibilityBySpeciesIdAsync(speciesId, userId);

        return Ok(result);
    }
}
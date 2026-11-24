using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.Admin;
using BotanIA.Application.Admin.DTOs;
using BotanIA.Application.Admin.Interfaces;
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
    private readonly IAdminService _adminService;

    public AdminController(IApiUsageTracker apiUsageTracker, IAdminService adminService)
    {
        _apiUsageTracker = apiUsageTracker;
        _adminService = adminService;
    }

    /// <summary>Consulta el consumo diario de las APIs externas configuradas (OpenWeather, PlantNet y Google Places).</summary>
    [HttpGet("api-usage")]
    [ProducesResponseType<List<ApiUsageSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetApiUsage(CancellationToken cancellationToken)
    {
        var resultado = await _apiUsageTracker.GetUsageSummaryAsync(cancellationToken);
        return Ok(resultado);
    }

    [HttpGet("users")]
    [ProducesResponseType<AdminUsersResponseDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
    {
        var users = await _adminService.GetUsersAsync(cancellationToken);
        return Ok(users);
    }

    [HttpPatch("users/{id:guid}/status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> SetUserStatus(
        Guid id,
        UpdateAdminUserStatusRequest request,
        CancellationToken cancellationToken)
    {
        var actingUserIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
                                ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub)
                                ?? User.FindFirstValue("sub");
        if (!Guid.TryParse(actingUserIdValue, out var actingUserId))
        {
            return Unauthorized();
        }

        var result = await _adminService.SetUserEnabledAsync(
            id,
            actingUserId,
            request.Enabled,
            cancellationToken);

        return result switch
        {
            AdminAccountStatusResult.Updated => NoContent(),
            AdminAccountStatusResult.NotFound => NotFound(new ProblemDetails
            {
                Title = "Usuario no encontrado"
            }),
            AdminAccountStatusResult.CannotDisableSelf => Conflict(new ProblemDetails
            {
                Title = "No podés suspender tu propia cuenta."
            }),
            AdminAccountStatusResult.CannotDisableLastAdmin => Conflict(new ProblemDetails
            {
                Title = "No se puede suspender al último administrador habilitado."
            }),
            AdminAccountStatusResult.ConcurrentUpdate => Conflict(new ProblemDetails
            {
                Title = "La cuenta cambió mientras se procesaba la acción. Actualizá la lista e intentá de nuevo."
            }),
            _ => throw new InvalidOperationException($"Resultado no contemplado: {result}.")
        };
    }
}


using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.Users.DTOs;
using BotanIA.Application.Users.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/users")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public class UsersController(IUserService userService) : ControllerBase
{
    /// <summary>Obtiene los datos del perfil del usuario autenticado.</summary>
    [HttpGet("me")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> GetMe(CancellationToken cancellationToken)
    {
        var profile = await userService.GetProfileAsync(GetCurrentUserId(), cancellationToken);
        if (profile is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Usuario no encontrado",
                Detail = "No se encontró un perfil activo para la sesión actual."
            });
        }

        return Ok(profile);
    }

    /// <summary>Actualiza los datos del perfil del usuario autenticado.</summary>
    [HttpPut("me")]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> UpdateMe(
        UpdateUserProfileDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await userService.UpdateProfileAsync(GetCurrentUserId(), request, cancellationToken);
            if (updated is null)
            {
                return NotFound(new ProblemDetails
                {
                    Title = "Usuario no encontrado",
                    Detail = "No se encontró un perfil activo para la sesión actual."
                });
            }

            return Ok(updated);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "No se pudo actualizar el perfil",
                Detail = ex.Message
            });
        }
    }

    private Guid GetCurrentUserId()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                          ?? User.FindFirst("sub")?.Value;

        if (string.IsNullOrEmpty(userIdValue) || !Guid.TryParse(userIdValue, out var userId))
        {
            throw new UnauthorizedAccessException("El token no contiene un identificador de usuario válido.");
        }

        return userId;
    }
}

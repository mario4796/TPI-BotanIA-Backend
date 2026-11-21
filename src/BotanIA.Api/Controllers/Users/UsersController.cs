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
public class UsersController(
    IUserService userService,
    IPlantImageNormalizer imageNormalizer) : ControllerBase
{
    private const int AvatarMaxDimension = 256;
    private const int AvatarJpegQuality = 75;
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

    /// <summary>Actualiza la foto de perfil del usuario autenticado.</summary>
    [HttpPut("me/avatar")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(PlantRequestHelper.FormLimitWithMetadata)]
    [RequestFormLimits(MultipartBodyLengthLimit = PlantRequestHelper.FormLimitWithMetadata)]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserProfileDto>> UpdateMyAvatar(
        [FromForm] UploadAvatarRequest request,
        CancellationToken cancellationToken)
    {
        if (PlantRequestHelper.ValidateRequiredImage(request.Photo) is { } imageError)
        {
            return BadRequest(imageError);
        }

        try
        {
            await using var upload = request.Photo!.OpenReadStream();
            await using var normalized = await imageNormalizer.NormalizeAsync(
                upload,
                AvatarMaxDimension,
                AvatarJpegQuality,
                cancellationToken);

            var updated = await userService.UpdateAvatarAsync(
                GetCurrentUserId(),
                normalized,
                "image/jpeg",
                cancellationToken);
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
        catch (InvalidDataException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "La imagen no se pudo procesar.",
                Detail = ex.Message
            });
        }
    }

    public sealed class UploadAvatarRequest
    {
        public IFormFile? Photo { get; set; }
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

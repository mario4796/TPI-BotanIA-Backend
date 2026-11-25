using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Application.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/users/me/notification-preferences")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public sealed class NotificationPreferencesController(INotificationPreferencesService preferencesService) : ControllerBase
{
    /// <summary>Obtiene las preferencias de canales y horario tranquilo del usuario autenticado.</summary>
    [HttpGet]
    [ProducesResponseType<NotificationPreferencesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationPreferencesDto>> GetMine(CancellationToken cancellationToken)
    {
        var dto = await preferencesService.GetMineAsync(User.GetRequiredUserId(), cancellationToken);
        return dto is null ? NotFound() : Ok(dto);
    }

    /// <summary>Guarda las preferencias de canales y horario tranquilo del usuario autenticado.</summary>
    [HttpPut]
    [ProducesResponseType<NotificationPreferencesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationPreferencesDto>> UpdateMine(
        [FromBody] UpdateNotificationPreferencesDto request,
        CancellationToken cancellationToken)
    {
        try
        {
            var updated = await preferencesService.UpdateMineAsync(
                User.GetRequiredUserId(),
                request,
                cancellationToken);
            return updated is null ? NotFound() : Ok(updated);
        }
        catch (PremiumFeatureRequiredException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, PlanProblemDetails.ForPremiumFeature(ex));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Preferencias de notificación inválidas",
                Detail = ex.Message
            });
        }
    }
}

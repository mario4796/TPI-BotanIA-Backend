using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/notifications")]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public class NotificationsController(INotificationService notificationService) : ControllerBase
{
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

    /// <summary>Obtiene todas las notificaciones activas de la persona autenticada, ordenadas por prioridad y fecha.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<NotificationDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> GetMine(CancellationToken cancellationToken)
    {
        var notifications = await notificationService.GetMineAsync(GetCurrentUserId(), cancellationToken);
        return Ok(notifications);
    }

    /// <summary>Marca la notificación como completada/resuelta y, si corresponde, completa la tarea asociada.</summary>
    [HttpPatch("{id:guid}/resolve")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Resolve(Guid id, CancellationToken cancellationToken)
    {
        var resolved = await notificationService.ResolveAsync(id, GetCurrentUserId(), cancellationToken);
        if (!resolved)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Notificación no encontrada",
                Detail = $"No se encontró la notificación con ID '{id}' para este usuario."
            });
        }

        return NoContent();
    }

    /// <summary>Marca un aviso como leído. Si ya lo estaba, lo deja igual.</summary>
    [HttpPost("{id:guid}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(Guid id, CancellationToken cancellationToken)
    {
        var updated = await notificationService.MarkReadAsync(id, GetCurrentUserId(), cancellationToken);
        if (!updated)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Aviso no encontrado",
                Detail = $"No se encontró el aviso con ID '{id}' para este usuario."
            });
        }

        return NoContent();
    }

    /// <summary>Marca como leídos los avisos pendientes de la persona autenticada.</summary>
    [HttpPost("read-all")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        await notificationService.MarkAllReadAsync(GetCurrentUserId(), cancellationToken);
        return NoContent();
    }
}

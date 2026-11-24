using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/email")]
public sealed class EmailController(IEmailNotificationService emailService) : ControllerBase
{
    /// <summary>Envía un correo electrónico manual de prueba a la dirección registrada del usuario autenticado.</summary>
    [HttpPost("test")]
    [Authorize]
    [EnableRateLimiting("email-test")]
    [ProducesResponseType<EmailTestResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<EmailTestResponseDto>> SendTestEmail(CancellationToken cancellationToken)
    {
        var result = await emailService.SendTestEmailAsync(User.GetRequiredUserId(), cancellationToken);
        return Ok(result);
    }
}

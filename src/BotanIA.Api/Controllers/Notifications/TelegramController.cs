using System.Security.Cryptography;
using System.Text;
using BotanIA.Api.Middleware;
using BotanIA.Application.Plans;
using BotanIA.Application.Telegram;
using BotanIA.Application.Telegram.DTOs;
using BotanIA.Application.Telegram.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/telegram")]
public sealed class TelegramController(
    ITelegramService telegramService,
    IOptions<TelegramOptions> telegramOptions) : ControllerBase
{
    /// <summary>Genera un código temporal de un solo uso para vincular el chat de Telegram del usuario.</summary>
    [HttpPost("link")]
    [Authorize]
    [RequirePremiumPlan(PlanFeatures.Telegram)]
    [ProducesResponseType<TelegramLinkResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TelegramLinkResponseDto>> CreateLink(CancellationToken cancellationToken)
    {
        var link = await telegramService.GenerateLinkAsync(User.GetRequiredUserId(), cancellationToken);
        if (link is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Usuario no encontrado",
                Detail = "No se encontró un perfil activo para la sesión actual."
            });
        }

        return Ok(link);
    }

    /// <summary>Desvincula el chat de Telegram asociado a la cuenta autenticada.</summary>
    [HttpDelete("link")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Unlink(CancellationToken cancellationToken)
    {
        var unlinked = await telegramService.UnlinkAsync(User.GetRequiredUserId(), cancellationToken);
        return unlinked ? NoContent() : NotFound();
    }

    /// <summary>Envía un mensaje manual de prueba al bot de Telegram del usuario vinculado.</summary>
    [HttpPost("test")]
    [Authorize]
    [RequirePremiumPlan(PlanFeatures.Telegram)]
    [ProducesResponseType<TelegramTestResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<TelegramTestResponseDto>> SendTestMessage(CancellationToken cancellationToken)
    {
        var result = await telegramService.SendTestMessageAsync(User.GetRequiredUserId(), cancellationToken);
        return Ok(result);
    }

    /// <summary>Recibe actualizaciones enviadas por Telegram mediante Webhook (producción HTTPS).</summary>
    [HttpPost("webhook")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ReceiveWebhook(
        [FromBody] TelegramUpdate update,
        CancellationToken cancellationToken)
    {
        var settings = telegramOptions.Value;
        if (!settings.Enabled)
        {
            return Ok();
        }

        if (string.IsNullOrWhiteSpace(settings.WebhookSecret)
            || !Request.Headers.TryGetValue("X-Telegram-Bot-Api-Secret-Token", out var headerValues)
            || !SecretsMatch(headerValues.ToString(), settings.WebhookSecret))
        {
            return Unauthorized();
        }

        await telegramService.ProcessUpdateAsync(update, cancellationToken);
        return Ok();
    }

    private static bool SecretsMatch(string provided, string expected)
    {
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        return CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes);
    }
}

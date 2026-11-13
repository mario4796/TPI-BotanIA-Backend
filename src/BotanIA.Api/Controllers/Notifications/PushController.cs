using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BotanIA.Application.Interfaces;
using BotanIA.Application.Notifications.DTOs;
using BotanIA.Application.Notifications.Interfaces;
using BotanIA.Domain.Entities;
using BotanIA.Infrastructure.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/push")]
public class PushController : ControllerBase
{
    private readonly IPushSubscriptionRepository _subscriptionRepository;
    private readonly IPushNotificationService _pushNotificationService;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IOptions<VapidOptions> _vapidOptions;
    private readonly ILogger<PushController> _logger;

    public PushController(
        IPushSubscriptionRepository subscriptionRepository,
        IPushNotificationService pushNotificationService,
        IUnitOfWork unitOfWork,
        IOptions<VapidOptions> vapidOptions,
        ILogger<PushController> logger)
    {
        _subscriptionRepository = subscriptionRepository;
        _pushNotificationService = pushNotificationService;
        _unitOfWork = unitOfWork;
        _vapidOptions = vapidOptions;
        _logger = logger;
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

    /// <summary>
    /// Devuelve la clave pública VAPID necesaria para que el navegador suscriba el dispositivo.
    /// </summary>
    [HttpGet("public-key")]
    [AllowAnonymous]
    [ProducesResponseType<VapidPublicKeyDto>(StatusCodes.Status200OK)]
    public ActionResult<VapidPublicKeyDto> GetPublicKey()
    {
        var publicKey = _vapidOptions.Value.PublicKey;
        if (string.IsNullOrWhiteSpace(publicKey))
        {
            return StatusCode(StatusCodes.Status500InternalServerError, "VAPID Public Key no está configurada.");
        }

        return Ok(new VapidPublicKeyDto(publicKey));
    }

    /// <summary>
    /// Registra o actualiza la suscripción Web Push del dispositivo actual para el usuario autenticado.
    /// </summary>
    [HttpPost("subscribe")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Subscribe(
        [FromBody] PushSubscriptionRequestDto request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Endpoint) ||
            request.Keys is null ||
            string.IsNullOrWhiteSpace(request.Keys.P256dh) ||
            string.IsNullOrWhiteSpace(request.Keys.Auth))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Datos de suscripción inválidos",
                Detail = "Se requiere un endpoint válido y las claves criptográficas (p256dh y auth)."
            });
        }

        var userId = GetCurrentUserId();
        var existing = await _subscriptionRepository.GetByEndpointAsync(request.Endpoint, cancellationToken);

        if (existing is not null)
        {
            // Si el endpoint ya existía, actualizamos el usuario y las credenciales
            existing.UserId = userId;
            existing.P256dh = request.Keys.P256dh;
            existing.Auth = request.Keys.Auth;
            existing.UserAgent = request.UserAgent ?? Request.Headers.UserAgent.ToString();
            existing.LastUsedAt = DateTimeOffset.UtcNow;
        }
        else
        {
            var subscription = new PushSubscription
            {
                UserId = userId,
                Endpoint = request.Endpoint,
                P256dh = request.Keys.P256dh,
                Auth = request.Keys.Auth,
                UserAgent = request.UserAgent ?? Request.Headers.UserAgent.ToString(),
                CreatedAt = DateTimeOffset.UtcNow,
                LastUsedAt = DateTimeOffset.UtcNow
            };

            await _subscriptionRepository.AddAsync(subscription, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Suscripción Push registrada exitosamente para el usuario {UserId}", userId);

        return NoContent();
    }

    /// <summary>
    /// Cancela la suscripción Web Push del dispositivo correspondiente al endpoint indicado.
    /// </summary>
    [HttpPost("unsubscribe")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Unsubscribe(
        [FromBody] string endpoint,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(endpoint))
        {
            await _subscriptionRepository.DeleteByEndpointAsync(endpoint, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return NoContent();
    }

    /// <summary>
    /// Envía una notificación Web Push de prueba a los dispositivos del usuario autenticado.
    /// </summary>
    [HttpPost("test")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> SendTestNotification(CancellationToken cancellationToken)
    {
        var userId = GetCurrentUserId();

        var message = new PushNotificationMessage(
            Title: "🌱 BotanIA - Prueba de Notificación",
            Body: $"¡Tu dispositivo está correctamente conectado para recibir alertas de BotanIA! ({DateTime.UtcNow:HH:mm:ss} UTC)",
            TargetUrl: "/inicio",
            Icon: "/logos/favicon.svg",
            Tag: $"test-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}",
            Priority: "normal"
        );

        var sentCount = await _pushNotificationService.SendToUserAsync(userId, message, cancellationToken);

        return Ok(new
        {
            success = sentCount > 0,
            sentCount,
            message = sentCount > 0
                ? $"Notificación push enviada a {sentCount} dispositivo(s)."
                : "No se encontraron suscripciones activas o falló el envío."
        });
    }
}

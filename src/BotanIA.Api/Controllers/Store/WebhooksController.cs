using System.Text.Json;
using BotanIA.Application.Store;
using BotanIA.Application.Store.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/webhooks")]
public sealed class WebhooksController : ControllerBase
{
    private readonly ICheckoutService _checkoutService;
    private readonly IMercadoPagoWebhookValidator _webhookValidator;

    public WebhooksController(
        ICheckoutService checkoutService,
        IMercadoPagoWebhookValidator webhookValidator)
    {
        _checkoutService = checkoutService;
        _webhookValidator = webhookValidator;
    }

    [HttpPost("mercadopago")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MercadoPago(
        [FromBody] JsonElement? body,
        [FromQuery(Name = "type")] string? typeQuery,
        [FromQuery(Name = "topic")] string? topicQuery,
        [FromQuery(Name = "data.id")] string? dataIdQuery,
        [FromQuery(Name = "id")] string? idQuery,
        [FromHeader(Name = "x-signature")] string? xSignature,
        [FromHeader(Name = "x-request-id")] string? xRequestId,
        CancellationToken cancellationToken)
    {
        // Fallback a los encabezados HTTP si no fueron inyectados por model binding
        xSignature ??= Request.Headers.TryGetValue("x-signature", out var sigVal) ? sigVal.ToString() : null;
        xRequestId ??= Request.Headers.TryGetValue("x-request-id", out var reqVal) ? reqVal.ToString() : null;

        // Mercado Pago puede enviar los datos en el JSON del body o por query string
        string? eventType = typeQuery ?? topicQuery;
        string? rawPaymentId = dataIdQuery ?? idQuery;

        if (body is { ValueKind: JsonValueKind.Object } json)
        {
            if (string.IsNullOrWhiteSpace(eventType) && json.TryGetProperty("type", out var typeProp))
                eventType = typeProp.GetString();

            if (string.IsNullOrWhiteSpace(rawPaymentId)
                && json.TryGetProperty("data", out var dataProp)
                && dataProp.ValueKind == JsonValueKind.Object
                && dataProp.TryGetProperty("id", out var idProp))
            {
                rawPaymentId = idProp.ValueKind == JsonValueKind.Number
                    ? idProp.GetInt64().ToString()
                    : idProp.GetString();
            }
        }

        // Validación de autenticidad según SEC-02 (firma HMAC, timestamp freshness, x-request-id)
        if (!_webhookValidator.Validate(xSignature, xRequestId, rawPaymentId))
        {
            return Unauthorized();
        }

        // Solo procesamos eventos de tipo "payment"
        if (string.Equals(eventType, "payment", StringComparison.OrdinalIgnoreCase)
            && long.TryParse(rawPaymentId, out var paymentId))
        {
            await _checkoutService.ProcessPaymentNotificationAsync(paymentId, cancellationToken);
        }

        // Siempre devolvemos 200 OK para confirmar recepción de notificaciones auténticas
        return Ok();
    }
}

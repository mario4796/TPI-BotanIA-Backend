using BotanIA.Application.Plans.Interfaces;
using BotanIA.Application.Store;
using BotanIA.Application.Store.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/webhooks")]
public sealed class WebhooksController : ControllerBase
{
    private readonly ICheckoutService _checkoutService;
    private readonly ISubscriptionService _subscriptionService;
    private readonly IMercadoPagoGateway _mercadoPagoGateway;
    private readonly IMercadoPagoWebhookValidator _webhookValidator;

    public WebhooksController(
        ICheckoutService checkoutService,
        ISubscriptionService subscriptionService,
        IMercadoPagoGateway mercadoPagoGateway,
        IMercadoPagoWebhookValidator webhookValidator)
    {
        _checkoutService = checkoutService;
        _subscriptionService = subscriptionService;
        _mercadoPagoGateway = mercadoPagoGateway;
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
        xSignature ??= Request.Headers.TryGetValue("x-signature", out var sigVal) ? sigVal.ToString() : null;
        xRequestId ??= Request.Headers.TryGetValue("x-request-id", out var reqVal) ? reqVal.ToString() : null;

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

        if (!_webhookValidator.Validate(xSignature, xRequestId, rawPaymentId))
        {
            return Unauthorized();
        }

        if (string.Equals(eventType, "payment", StringComparison.OrdinalIgnoreCase)
            && long.TryParse(rawPaymentId, out var paymentId))
        {
            var payment = await _mercadoPagoGateway.GetPaymentDetailsAsync(paymentId, cancellationToken);
            if (payment is not null
                && !string.IsNullOrWhiteSpace(payment.ExternalReference)
                && payment.ExternalReference.StartsWith("sub:", StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(payment.ExternalReference.AsSpan(4), out var subscriptionId))
            {
                await _subscriptionService.ProcessSubscriptionPaymentAsync(subscriptionId, payment, cancellationToken);
            }
            else
            {
                await _checkoutService.ProcessPaymentNotificationAsync(paymentId, cancellationToken);
            }
        }

        return Ok();
    }
}
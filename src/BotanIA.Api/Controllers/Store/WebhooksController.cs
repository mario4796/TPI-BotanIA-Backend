using System.Text.Json;
using BotanIA.Application.Store;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/webhooks")]
public sealed class WebhooksController : ControllerBase
{
    private readonly ICheckoutService _checkoutService;

    public WebhooksController(ICheckoutService checkoutService)
    {
        _checkoutService = checkoutService;
    }

    [HttpPost("mercadopago")]
    [AllowAnonymous]
    public async Task<IActionResult> MercadoPago(
        [FromBody] JsonElement? body,
        [FromQuery(Name = "type")] string? typeQuery,
        [FromQuery(Name = "topic")] string? topicQuery,
        [FromQuery(Name = "data.id")] string? dataIdQuery,
        [FromQuery(Name = "id")] string? idQuery,
        CancellationToken cancellationToken)
    {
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

        // Solo procesamos eventos de tipo "payment"
        if (string.Equals(eventType, "payment", StringComparison.OrdinalIgnoreCase)
            && long.TryParse(rawPaymentId, out var paymentId))
        {
            await _checkoutService.ProcessPaymentNotificationAsync(paymentId, cancellationToken);
        }

        // Siempre devolvemos 200 OK para confirmar recepción y frenar reintentos de MP
        return Ok();
    }
}

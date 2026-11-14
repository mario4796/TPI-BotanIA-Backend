using System.Security.Claims;
using BotanIA.Application.Store;
using BotanIA.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController : ControllerBase
{
    private readonly ICheckoutService _checkoutService;
    private readonly IShippingService _shippingService;

    public OrdersController(ICheckoutService checkoutService, IShippingService shippingService)
    {
        _checkoutService = checkoutService;
        _shippingService = shippingService;
    }

    [HttpPost("shipping-quote")]
    [Authorize(Roles = "user")]
    public async Task<ActionResult<ShippingQuote>> GetShippingQuote(
        [FromBody] ShippingAddress request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Address) || string.IsNullOrWhiteSpace(request.PostalCode))
            return BadRequest("La dirección y el código postal son obligatorios.");

        return Ok(await _shippingService.CalculateAsync(request, cancellationToken));
    }

    // 1. Iniciar compra y obtener link de Mercado Pago (Solo rol "user")
    [HttpPost("checkout")]
    [Authorize(Roles = "user")]
    public async Task<ActionResult<CheckoutResponse>> Checkout(
        [FromBody] CreateCheckoutRequest request,
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirstValue("sub");
        var emailClaim = User.FindFirstValue(ClaimTypes.Email)
                         ?? User.FindFirstValue("email")
                         ?? "comprador@botania.com";

        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized("Token inválido.");

        var response = await _checkoutService.CreateOrderAndPreferenceAsync(
            userId, emailClaim, request, cancellationToken);

        return Ok(response);
    }

    // 2. Historial de compras del usuario logueado
    [HttpGet("my-orders")]
    [Authorize(Roles = "user")]
    public async Task<ActionResult<IReadOnlyList<Order>>> GetMyOrders(
        CancellationToken cancellationToken)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirstValue("sub");

        if (!Guid.TryParse(userIdClaim, out var userId))
            return Unauthorized("Token inválido.");

        var orders = await _checkoutService.GetUserOrdersAsync(userId, cancellationToken);
        return Ok(orders);
    }

    // 3. Panel del Admin: listar todos los pedidos (ej: GET /api/orders?status=approved)
    [HttpGet]
    [Authorize(Roles = "admin")]
    public async Task<ActionResult<IReadOnlyList<Order>>> GetAllOrders(
        [FromQuery] string? status,
        CancellationToken cancellationToken)
    {
        var orders = await _checkoutService.GetAllOrdersAsync(status, cancellationToken);
        return Ok(orders);
    }

    // 4. Panel del Admin: marcar pedido pagado como enviado
    [HttpPatch("{orderId:guid}/ship")]
    [Authorize(Roles = "admin")]
    public async Task<IActionResult> MarkAsShipped(
        Guid orderId,
        CancellationToken cancellationToken)
    {
        var updated = await _checkoutService.MarkOrderAsShippedAsync(orderId, cancellationToken);
        if (!updated)
            return NotFound("Orden no encontrada o todavía no está aprobada.");

        return NoContent();
    }
}
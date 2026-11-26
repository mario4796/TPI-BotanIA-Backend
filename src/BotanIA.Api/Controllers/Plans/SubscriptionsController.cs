using System.Security.Claims;
using BotanIA.Application.Plans.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BotanIA.Api.Controllers.Plans;

[ApiController]
[Route("api/subscriptions")]
public sealed class SubscriptionsController : ControllerBase
{
    private readonly ISubscriptionService _subscriptionService;

    public SubscriptionsController(ISubscriptionService subscriptionService)
    {
        _subscriptionService = subscriptionService;
    }

    [HttpPost("checkout")]
    [Authorize(Roles = "user")]
    public async Task<ActionResult<SubscriptionCheckoutResponse>> CreateCheckout(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized("Token inválido.");

        var emailClaim = User.FindFirstValue(ClaimTypes.Email)
                         ?? User.FindFirstValue("email")
                         ?? "comprador@botania.com";

        var response = await _subscriptionService.CreateSubscriptionCheckoutAsync(
            userId,
            emailClaim,
            cancellationToken);

        return Ok(response);
    }

    [HttpGet("me")]
    [Authorize(Roles = "user")]
    public async Task<ActionResult<SubscriptionStatusResponse>> GetMySubscription(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
            return Unauthorized("Token inválido.");

        var status = await _subscriptionService.GetUserSubscriptionStatusAsync(userId, cancellationToken);
        return Ok(status);
    }

    private bool TryGetUserId(out Guid userId)
    {
        var userIdClaim = User.FindFirstValue(ClaimTypes.NameIdentifier)
                          ?? User.FindFirstValue("sub");
        return Guid.TryParse(userIdClaim, out userId);
    }
}
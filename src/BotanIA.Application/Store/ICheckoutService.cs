using BotanIA.Domain.Entities;

namespace BotanIA.Application.Store;

public record CheckoutItemDto(Guid ProductId, int Quantity);

public record CreateCheckoutRequest(
    List<CheckoutItemDto> Items,
    string Address = "",
    string PostalCode = "");

public record CheckoutResponse(Guid OrderId, string InitPoint);

public interface ICheckoutService
{
    Task<CheckoutResponse> CreateOrderAndPreferenceAsync(
        Guid userId,
        string userEmail,
        CreateCheckoutRequest request,
        CancellationToken cancellationToken = default);

    Task ProcessPaymentNotificationAsync(
        long paymentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Order>> GetUserOrdersAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Order>> GetAllOrdersAsync(string? status = null, CancellationToken cancellationToken = default);
    Task<bool> MarkOrderAsShippedAsync(Guid orderId, CancellationToken cancellationToken = default);
}
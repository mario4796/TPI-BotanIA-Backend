namespace BotanIA.Application.Store;

public sealed record CheckoutItemDto(Guid ProductId, int Quantity);

public sealed record CreateCheckoutRequest(
    List<CheckoutItemDto> Items,
    string Address = "",
    string PostalCode = "");

public sealed record CheckoutResponse(Guid OrderId, string InitPoint);

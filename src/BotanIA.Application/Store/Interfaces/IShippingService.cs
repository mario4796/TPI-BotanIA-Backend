namespace BotanIA.Application.Store;

public interface IShippingService
{
    Task<ShippingQuote> CalculateAsync(
        ShippingAddress address,
        CancellationToken cancellationToken = default);
}

namespace BotanIA.Application.Store.Interfaces;

public record MpPreferenceItem(string ProductId, string Title, int Quantity, decimal UnitPrice);

public record MpPaymentDetails(string PaymentId, string Status, string? ExternalReference);

public interface IMercadoPagoGateway
{
    Task<string> CreatePreferenceAsync(
        Guid orderId,
        string payerEmail,
        IReadOnlyList<MpPreferenceItem> items,
        CancellationToken cancellationToken = default);

    Task<string> CreateSubscriptionPreferenceAsync(
        Guid subscriptionId,
        string payerEmail,
        MpPreferenceItem item,
        CancellationToken cancellationToken = default);

    Task<MpPaymentDetails?> GetPaymentDetailsAsync(
        long paymentId,
        CancellationToken cancellationToken = default);
}
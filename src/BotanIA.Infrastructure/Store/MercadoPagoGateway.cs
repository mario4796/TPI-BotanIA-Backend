using BotanIA.Application.Store.Interfaces;
using MercadoPago.Client.Payment;
using MercadoPago.Client.Preference;
using MercadoPago.Config;
using MercadoPago.Resource.Payment;
using MercadoPago.Resource.Preference;
using Microsoft.Extensions.Configuration;

namespace BotanIA.Infrastructure.Store;

public sealed class MercadoPagoGateway : IMercadoPagoGateway
{
    private readonly IConfiguration _configuration;

    public MercadoPagoGateway(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public Task<string> CreatePreferenceAsync(
        Guid orderId,
        string payerEmail,
        IReadOnlyList<MpPreferenceItem> items,
        CancellationToken cancellationToken = default)
    {
        var encodedOrderId = Uri.EscapeDataString(orderId.ToString());

        return CreatePreferenceCoreAsync(
            externalReference: orderId.ToString(),
            payerEmail: payerEmail,
            items: items,
            successPathAndQuery: $"/tienda/checkout/success?orderId={encodedOrderId}",
            failurePathAndQuery: $"/tienda/checkout/failure?orderId={encodedOrderId}",
            pendingPathAndQuery: $"/tienda/checkout/pending?orderId={encodedOrderId}",
            cancellationToken: cancellationToken);
    }

    public Task<string> CreateSubscriptionPreferenceAsync(
        Guid subscriptionId,
        string payerEmail,
        MpPreferenceItem item,
        CancellationToken cancellationToken = default)
    {
        var encodedSubId = Uri.EscapeDataString(subscriptionId.ToString());

        return CreatePreferenceCoreAsync(
            externalReference: $"sub:{subscriptionId}",
            payerEmail: payerEmail,
            items: [item],
            successPathAndQuery: $"/plan/checkout/success?subscriptionId={encodedSubId}",
            failurePathAndQuery: $"/plan/checkout/failure?subscriptionId={encodedSubId}",
            pendingPathAndQuery: $"/plan/checkout/pending?subscriptionId={encodedSubId}",
            cancellationToken: cancellationToken);
    }

    private async Task<string> CreatePreferenceCoreAsync(
        string externalReference,
        string payerEmail,
        IReadOnlyList<MpPreferenceItem> items,
        string successPathAndQuery,
        string failurePathAndQuery,
        string pendingPathAndQuery,
        CancellationToken cancellationToken)
    {
        MercadoPagoConfig.AccessToken = _configuration["MercadoPago:AccessToken"]
            ?? throw new InvalidOperationException("Falta configurar MercadoPago:AccessToken.");

        var frontendUrl = _configuration["Frontend:BaseUrl"] ?? "http://localhost:4200";
        var backendUrl = _configuration["Backend:BaseUrl"] ?? "https://tu-api.azurewebsites.net";
        var autoReturnEnabled = _configuration.GetValue<bool>("MercadoPago:AutoReturn");
        var canUseAutoReturn = autoReturnEnabled
            && Uri.TryCreate(frontendUrl, UriKind.Absolute, out var frontendUri)
            && frontendUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase);

        var preferenceRequest = new PreferenceRequest
        {
            Items = items.Select(i => new PreferenceItemRequest
            {
                Id = i.ProductId,
                Title = i.Title,
                Quantity = i.Quantity,
                UnitPrice = i.UnitPrice,
                CurrencyId = "ARS"
            }).ToList(),
            Payer = new PreferencePayerRequest { Email = payerEmail },
            ExternalReference = externalReference,
            BackUrls = new PreferenceBackUrlsRequest
            {
                Success = $"{frontendUrl}{successPathAndQuery}",
                Failure = $"{frontendUrl}{failurePathAndQuery}",
                Pending = $"{frontendUrl}{pendingPathAndQuery}"
            },
            AutoReturn = canUseAutoReturn ? "approved" : null,
            NotificationUrl = $"{backendUrl}/api/webhooks/mercadopago"
        };

        var client = new PreferenceClient();
        Preference preference = await client.CreateAsync(preferenceRequest, cancellationToken: cancellationToken);

        return preference.InitPoint;
    }

    public async Task<MpPaymentDetails?> GetPaymentDetailsAsync(
        long paymentId,
        CancellationToken cancellationToken = default)
    {
        MercadoPagoConfig.AccessToken = _configuration["MercadoPago:AccessToken"]
            ?? throw new InvalidOperationException("Falta configurar MercadoPago:AccessToken.");

        var client = new PaymentClient();
        Payment payment = await client.GetAsync(paymentId, cancellationToken: cancellationToken);

        if (payment is null)
            return null;

        return new MpPaymentDetails(
            payment.Id?.ToString() ?? paymentId.ToString(),
            payment.Status ?? string.Empty,
            payment.ExternalReference);
    }
}
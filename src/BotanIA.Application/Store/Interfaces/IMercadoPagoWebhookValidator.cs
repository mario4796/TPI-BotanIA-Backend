namespace BotanIA.Application.Store.Interfaces;

public interface IMercadoPagoWebhookValidator
{
    bool Validate(string? xSignature, string? xRequestId, string? dataId);
}

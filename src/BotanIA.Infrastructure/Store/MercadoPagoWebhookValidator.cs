using System.Security.Cryptography;
using System.Text;
using BotanIA.Application.Store.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BotanIA.Infrastructure.Store;

public sealed class MercadoPagoWebhookValidator : IMercadoPagoWebhookValidator
{
    private readonly IConfiguration _configuration;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MercadoPagoWebhookValidator> _logger;
    private readonly int _toleranceSeconds;

    public MercadoPagoWebhookValidator(
        IConfiguration configuration,
        TimeProvider? timeProvider = null,
        ILogger<MercadoPagoWebhookValidator>? logger = null,
        int toleranceSeconds = 300)
    {
        _configuration = configuration;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<MercadoPagoWebhookValidator>.Instance;
        _toleranceSeconds = toleranceSeconds;
    }

    public bool Validate(string? xSignature, string? xRequestId, string? dataId)
    {
        if (string.IsNullOrWhiteSpace(xSignature) ||
            string.IsNullOrWhiteSpace(xRequestId) ||
            string.IsNullOrWhiteSpace(dataId))
        {
            _logger.LogWarning("Webhook de Mercado Pago rechazado: encabezados de firma o dataId faltantes.");
            return false;
        }

        var secret = _configuration["MercadoPago:WebhookSecret"];
        if (string.IsNullOrWhiteSpace(secret))
        {
            _logger.LogWarning("Webhook de Mercado Pago rechazado: 'MercadoPago:WebhookSecret' no está configurado.");
            return false;
        }

        // x-signature format: ts=[timestamp],v1=[hash]
        string? ts = null;
        string? v1 = null;

        var parts = xSignature.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var part in parts)
        {
            var keyValue = part.Split('=', 2, StringSplitOptions.TrimEntries);
            if (keyValue.Length != 2)
                continue;

            if (keyValue[0].Equals("ts", StringComparison.OrdinalIgnoreCase))
                ts = keyValue[1];
            else if (keyValue[0].Equals("v1", StringComparison.OrdinalIgnoreCase))
                v1 = keyValue[1];
        }

        if (string.IsNullOrWhiteSpace(ts) || string.IsNullOrWhiteSpace(v1))
        {
            _logger.LogWarning("Webhook de Mercado Pago rechazado: formato de x-signature inválido.");
            return false;
        }

        // Validación de timestamp para prevenir ataques de replay
        if (!long.TryParse(ts, out var timestampSeconds))
        {
            _logger.LogWarning("Webhook de Mercado Pago rechazado: timestamp no numérico ({Timestamp}).", ts);
            return false;
        }

        var nowSeconds = _timeProvider.GetUtcNow().ToUnixTimeSeconds();
        if (Math.Abs(nowSeconds - timestampSeconds) > _toleranceSeconds)
        {
            _logger.LogWarning(
                "Webhook de Mercado Pago rechazado: timestamp fuera de tolerancia ({TimestampSeconds} vs {NowSeconds}).",
                timestampSeconds, nowSeconds);
            return false;
        }

        // Plantilla según documentación oficial de Mercado Pago:
        // id:[data.id_url];request-id:[x-request-id_header];ts:[ts_header];
        var manifest = $"id:{dataId};request-id:{xRequestId};ts:{ts};";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hashBytes = hmac.ComputeHash(Encoding.UTF8.GetBytes(manifest));
        var calculatedHex = Convert.ToHexString(hashBytes).ToLowerInvariant();

        byte[] calculatedBytes = Encoding.UTF8.GetBytes(calculatedHex);
        byte[] receivedBytes = Encoding.UTF8.GetBytes(v1.ToLowerInvariant());

        if (calculatedBytes.Length != receivedBytes.Length ||
            !CryptographicOperations.FixedTimeEquals(calculatedBytes, receivedBytes))
        {
            _logger.LogWarning("Webhook de Mercado Pago rechazado: la firma HMAC no coincide.");
            return false;
        }

        return true;
    }
}

using System.Security.Cryptography;
using System.Text;
using BotanIA.Infrastructure.Store;
using Microsoft.Extensions.Configuration;

namespace BotanIA.Integration.Tests.Store;

public sealed class MercadoPagoWebhookValidatorTests
{
    private const string TestSecret = "test-webhook-secret-key-123456789";

    private sealed class TestTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static (string xSignature, string xRequestId, string dataId) GenerateValidWebhookData(
        string secret,
        string dataId,
        DateTimeOffset timestamp)
    {
        var requestId = Guid.NewGuid().ToString();
        var ts = timestamp.ToUnixTimeSeconds().ToString();
        var manifest = $"id:{dataId};request-id:{requestId};ts:{ts};";

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        var hash = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(manifest))).ToLowerInvariant();
        var xSignature = $"ts={ts},v1={hash}";

        return (xSignature, requestId, dataId);
    }

    [Fact]
    public void queAlValidarConParametrosNulosOVaciosRetorneFalse()
    {
        // Given
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["MercadoPago:WebhookSecret"] = TestSecret })
            .Build();
        var validator = new MercadoPagoWebhookValidator(config);

        // When & Then
        Assert.False(validator.Validate(null, "req-1", "123"));
        Assert.False(validator.Validate("", "req-1", "123"));
        Assert.False(validator.Validate("ts=1,v1=abc", null, "123"));
        Assert.False(validator.Validate("ts=1,v1=abc", "", "123"));
        Assert.False(validator.Validate("ts=1,v1=abc", "req-1", null));
        Assert.False(validator.Validate("ts=1,v1=abc", "req-1", ""));
    }

    [Fact]
    public void queAlValidarSinSecretConfiguradoRetorneFalse()
    {
        // Given
        var config = new ConfigurationBuilder().Build(); // No Secret
        var validator = new MercadoPagoWebhookValidator(config);

        // When
        var result = validator.Validate("ts=123,v1=abc", "req-1", "data-1");

        // Then
        Assert.False(result);
    }

    [Fact]
    public void queAlValidarConTimestampExpiradoRetorneFalse()
    {
        // Given
        var now = new DateTimeOffset(2026, 11, 24, 20, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["MercadoPago:WebhookSecret"] = TestSecret })
            .Build();
        var validator = new MercadoPagoWebhookValidator(config, timeProvider, toleranceSeconds: 300);

        // Timestamp de hace 10 minutos (600 segundos atrás, tolerancia = 300)
        var expiredTime = now.AddMinutes(-10);
        var (xSignature, requestId, dataId) = GenerateValidWebhookData(TestSecret, "12345", expiredTime);

        // When
        var result = validator.Validate(xSignature, requestId, dataId);

        // Then
        Assert.False(result);
    }

    [Fact]
    public void queAlValidarConFirmaInvalidaRetorneFalse()
    {
        // Given
        var now = new DateTimeOffset(2026, 11, 24, 20, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["MercadoPago:WebhookSecret"] = TestSecret })
            .Build();
        var validator = new MercadoPagoWebhookValidator(config, timeProvider);

        var (xSignature, requestId, dataId) = GenerateValidWebhookData("otro-secret-distinto", "12345", now);

        // When
        var result = validator.Validate(xSignature, requestId, dataId);

        // Then
        Assert.False(result);
    }

    [Fact]
    public void queAlValidarConFirmaValidaRetorneTrue()
    {
        // Given
        var now = new DateTimeOffset(2026, 11, 24, 20, 0, 0, TimeSpan.Zero);
        var timeProvider = new TestTimeProvider(now);

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["MercadoPago:WebhookSecret"] = TestSecret })
            .Build();
        var validator = new MercadoPagoWebhookValidator(config, timeProvider);

        var (xSignature, requestId, dataId) = GenerateValidWebhookData(TestSecret, "999888", now);

        // When
        var result = validator.Validate(xSignature, requestId, dataId);

        // Then
        Assert.True(result);
    }
}

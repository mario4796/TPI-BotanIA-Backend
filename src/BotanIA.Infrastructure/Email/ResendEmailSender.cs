using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BotanIA.Application.Email;
using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Infrastructure.Email;

/// <summary>Cliente HTTPS transaccional para envío de correos mediante la API de Resend.</summary>
public sealed class ResendEmailSender(
    HttpClient httpClient,
    IOptions<EmailOptions> options,
    ILogger<ResendEmailSender> logger) : IEmailSender
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return new EmailSendResult(EmailSendOutcome.NotConfigured, ErrorMessage: "El envío por email no está configurado.");
        }

        if (string.IsNullOrWhiteSpace(message.ToEmail))
        {
            return new EmailSendResult(EmailSendOutcome.PermanentFailure, ErrorMessage: "El destinatario no tiene email válido.");
        }

        if (!Uri.TryCreate(settings.BaseUrl.TrimEnd('/') + "/emails", UriKind.Absolute, out var endpointUri)
            || !string.Equals(endpointUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError("Configuración Email:BaseUrl inválida; se requiere HTTPS absoluto.");
            return new EmailSendResult(EmailSendOutcome.NotConfigured, ErrorMessage: "Email:BaseUrl debe usar HTTPS.");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, endpointUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        if (!string.IsNullOrWhiteSpace(message.IdempotencyKey))
        {
            request.Headers.TryAddWithoutValidation("Idempotency-Key", SanitizeHeaderValue(message.IdempotencyKey));
        }

        var fromAddress = FormatFromHeader(settings.FromName, settings.FromAddress);
        request.Content = JsonContent.Create(new
        {
            from = fromAddress,
            to = new[] { message.ToEmail.Trim() },
            subject = message.Subject.Trim(),
            html = message.HtmlBody,
            text = message.TextBody
        }, options: JsonOptions);

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            var body = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var ok = TryDeserialize<ResendSuccessResponse>(body);
                return new EmailSendResult(EmailSendOutcome.Sent, ProviderMessageId: ok?.Id);
            }

            var apiError = TryExtractErrorMessage(body);

            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity)
            {
                logger.LogWarning(
                    "Proveedor de email rechazó permanentemente el envío (HTTP {StatusCode}): {Error}",
                    (int)response.StatusCode,
                    apiError);
                return new EmailSendResult(EmailSendOutcome.PermanentFailure, ErrorMessage: apiError);
            }

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                logger.LogError(
                    "Error de autenticación/permiso con proveedor de email (HTTP {StatusCode}): {Error}",
                    (int)response.StatusCode,
                    apiError);
                return new EmailSendResult(EmailSendOutcome.TransientFailure, ErrorMessage: apiError);
            }

            logger.LogWarning(
                "Fallo temporal enviando email (HTTP {StatusCode}): {Error}",
                (int)response.StatusCode,
                apiError);
            return new EmailSendResult(EmailSendOutcome.TransientFailure, ErrorMessage: apiError);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "Error de red o timeout comunicándose con el proveedor de email.");
            return new EmailSendResult(EmailSendOutcome.TransientFailure, ErrorMessage: ex.Message);
        }
    }

    private static string FormatFromHeader(string? fromName, string fromAddress)
    {
        var cleanAddress = fromAddress.Trim();
        if (string.IsNullOrWhiteSpace(fromName))
        {
            return cleanAddress;
        }

        var cleanName = SanitizeHeaderValue(fromName).Replace("<", string.Empty).Replace(">", string.Empty);
        return string.IsNullOrWhiteSpace(cleanName)
            ? cleanAddress
            : $"{cleanName} <{cleanAddress}>";
    }

    private static string SanitizeHeaderValue(string value) =>
        value.Replace("\r", string.Empty).Replace("\n", string.Empty).Trim();

    private static string TryExtractErrorMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return "Respuesta vacía del proveedor de email.";
        }

        var parsed = TryDeserialize<ResendErrorResponse>(body);
        if (!string.IsNullOrWhiteSpace(parsed?.Message))
        {
            return parsed.Message;
        }

        return body.Length > 300 ? body[..300] : body;
    }

    private static T? TryDeserialize<T>(string body) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed class ResendSuccessResponse
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }
    }

    private sealed class ResendErrorResponse
    {
        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}

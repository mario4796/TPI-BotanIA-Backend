using BotanIA.Application.Email.DTOs;
using BotanIA.Application.Email.Interfaces;
using BotanIA.Application.Notifications.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BotanIA.Application.Email;

public sealed class EmailNotificationService(
    IAppUserRepository users,
    INotificationPreferencesRepository preferencesRepository,
    IEmailSender emailSender,
    IOptions<EmailOptions> options,
    TimeProvider clock,
    ILogger<EmailNotificationService> logger) : IEmailNotificationService
{
    public async Task<EmailTestResponseDto> SendTestEmailAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await users.GetByIdAsync(userId, cancellationToken);
        if (user is null || user.DisabledAt is not null || string.IsNullOrWhiteSpace(user.Email))
        {
            return new EmailTestResponseDto(
                false,
                "No encontramos un correo electrónico activo en tu perfil.");
        }

        var prefs = await preferencesRepository.GetByUserIdAsync(userId, cancellationToken);
        if (prefs is not null && !prefs.EmailEnabled)
        {
            return new EmailTestResponseDto(
                false,
                "Tenés pausado el canal de correo electrónico. Activá y guardá tus preferencias para enviar la prueba.");
        }

        var settings = options.Value;
        if (!settings.IsConfigured)
        {
            return new EmailTestResponseDto(
                false,
                "El envío por correo electrónico todavía no está configurado en el servidor.");
        }

        var now = clock.GetUtcNow();
        var (subject, html, text) = EmailNotificationFormatter.FormatManualTestEmail(
            user.DisplayName,
            settings.FrontendBaseUrl,
            now,
            settings.RequireHttpsLinks);

        var result = await emailSender.SendAsync(
            new EmailMessage(
                ToEmail: user.Email,
                Subject: subject,
                HtmlBody: html,
                TextBody: text,
                ToName: user.DisplayName),
            cancellationToken);

        if (result.Outcome == EmailSendOutcome.Sent)
        {
            return new EmailTestResponseDto(
                true,
                $"Correo de prueba enviado a {user.Email}.");
        }

        if (result.Outcome == EmailSendOutcome.PermanentFailure)
        {
            logger.LogWarning("El proveedor rechazó el correo de prueba para el usuario {UserId}: {Error}", userId, result.ErrorMessage);
            return new EmailTestResponseDto(
                false,
                "El proveedor rechazó tu dirección de correo. Revisá que el email de tu perfil sea válido.");
        }

        logger.LogWarning("Fallo temporal enviando correo de prueba para el usuario {UserId}: {Error}", userId, result.ErrorMessage);
        return new EmailTestResponseDto(
            false,
            "No pudimos enviar el correo de prueba en este momento. Intentá de nuevo en unos minutos.");
    }
}

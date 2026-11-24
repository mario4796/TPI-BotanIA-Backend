using BotanIA.Application.Email.DTOs;

namespace BotanIA.Application.Email.Interfaces;

/// <summary>Puerto genérico para envío de correos transaccionales sobre HTTPS.</summary>
public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}

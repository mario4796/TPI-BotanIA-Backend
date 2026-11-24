using BotanIA.Application.Email.DTOs;

namespace BotanIA.Application.Email.Interfaces;

public interface IEmailNotificationService
{
    Task<EmailTestResponseDto> SendTestEmailAsync(Guid userId, CancellationToken cancellationToken = default);
}

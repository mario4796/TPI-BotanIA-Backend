namespace BotanIA.Application.Email.DTOs;

public enum EmailSendOutcome
{
    Sent,
    NotConfigured,
    PermanentFailure,
    TransientFailure
}

public sealed record EmailMessage(
    string ToEmail,
    string Subject,
    string HtmlBody,
    string TextBody,
    string? ToName = null,
    string? IdempotencyKey = null);

public sealed record EmailSendResult(
    EmailSendOutcome Outcome,
    string? ProviderMessageId = null,
    string? ErrorMessage = null);

public sealed record EmailTestResponseDto(
    bool Success,
    string Message);
